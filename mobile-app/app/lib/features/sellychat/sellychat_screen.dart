// Phase 11: «💬 محادثاتي» (SellyChat), api/inbox-admin.ashx, the same as admin.html's data-page="sc":
//   GET = {testers, seats, all, minPlan, stores}; POST ?action=save {all, testers, seats} answers with the same state.
//   The form saves with its button only (not when the switch changes), «مين شايفها؟», and «المتاجر اللي بتستخدمها»: 10 a page from
//   the server with a search (?page=&q=, like the web's scPage / #scQ), sent with every call, the save too. Another page or a search
//   loads only that list again (the form keeps what was typed).
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../shops/page_top.dart';
import '../wa/widgets.dart' show PageNav;

class SellyChatScreen extends StatefulWidget {
  const SellyChatScreen({super.key});
  @override
  State<SellyChatScreen> createState() => _SellyChatScreenState();
}

class _SellyChatScreenState extends State<SellyChatScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final testers = TextEditingController(), seats = TextEditingController();
  bool all = false;
  Json? d;
  // the lowest plan's name (superadmin.ashx?action=plans), for «مين شايفها؟»
  Map<int, String>? plans;

  /// the stores' page and search (the web's scPage / #scQ)
  int page = 1, seq = 0;
  String q = '';
  bool listing = false;
  final storesKey = GlobalKey();

  Map<String, String> get _qs => {'page': '$page', 'q': q};

  @override
  void dispose() {
    testers.dispose();
    seats.dispose();
    super.dispose();
  }

  Future<Json> _load() async {
    final r = asJson(await Api.I.get('inbox-admin.ashx', q: _qs));
    await _plans(r);
    _take(r);
    return r;
  }

  /// another page / search of the stores: only the list changes; a new page brings its top back into view when it is above the screen
  Future<void> _list({int? toPage, String? search}) async {
    final my = ++seq;
    setState(() {
      if (search != null) q = search;
      page = toPage ?? 1;
      listing = true;
    });
    try {
      final r = asJson(await Api.I.get('inbox-admin.ashx', q: _qs));
      if (!mounted || my != seq) return;
      setState(() {
        d = r;
        page = r.i('page', 1);
        listing = false;
      });
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() => listing = false);
      toast(context, errText(e), error: true);
      return;
    }
    if (toPage != null) pageTop(storesKey);
  }

  Future<void> _plans(Json r) async {
    if (r.i('minPlan') <= 0 || (plans != null && plans!.containsKey(r.i('minPlan')))) return;
    try {
      final p = await Api.I.sa('plans');
      plans = {for (final x in p.ls('plans')) x.i('id'): x.s('name')};
    } catch (_) {}
  }

  void _take(Json r) {
    d = r;
    page = r.i('page', 1);
    all = r.b('all');
    testers.text = r.s('testers');
    seats.text = r.s('seats', '5');
  }

  // like the web: {all, testers, seats: Number(..) || 5}
  Future<void> _save() async {
    final n = readNumber(seats.text);
    final body = {'all': all, 'testers': testers.text, 'seats': n == null || n == 0 ? 5 : (n == n.roundToDouble() ? n.round() : n)};
    final r = asJson(await Api.I.post('inbox-admin.ashx', body, q: {'action': 'save', ..._qs}));
    await _plans(r);
    if (!mounted) return;
    setState(() => _take(r));
    toast(context, 'اتحفظ ✓');
  }

  static int _testerCount(String t) => t.split(RegExp(r'[,\s،]+')).where((x) => x.isNotEmpty).length;

  String _who(Json d) {
    final n = _testerCount(d.s('testers'));
    if (d.b('all')) return 'كل المتاجر';
    if (d.i('minPlan') > 0) {
      final name = plans?[d.i('minPlan')] ?? '';
      return (name.isEmpty ? 'الباقات من اللي اخترتها وأعلى' : 'الباقات من «$name» وأعلى') + (n > 0 ? ' + ${fmt(n)} متجر تجربة' : '');
    }
    return n > 0 ? '${fmt(n)} متجر تجربة + متجر Sellybot' : 'متجر Sellybot بس';
  }

  String _hint(Json d) => d.b('all')
      ? 'كل تاجر باقته شغالة أو في التجربة بيشوفها في لوحته. اللي باقته خلصت بيشوف التاب، ولما يفتحها بيطلع له إنه يجدّد.'
      : d.i('minPlan') > 0
          ? 'التجار اللي باقتهم فيها «محادثاتي» بيشوفوها في لوحتهم.'
          : 'مقفولة على التجار. عشان تفتحها لكل المتاجر شغّل «مفتوحة لكل المتاجر» فوق، أو من «الباقات والخصومات» ← المميزات ← «💬 محادثاتي» اختار أقل باقة فيها.';

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'محادثاتي',
      actions: [IconButton(tooltip: 'تحديث', icon: const Icon(Icons.refresh_rounded), onPressed: () => key.currentState?.reload())],
      body: LoadView<Json>(
        key: key,
        load: _load,
        builder: (context, data, reload) {
          final x = d ?? data;
          final rows = x.ls('stores');
          return Items([
            CardBox(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                const Text('«💬 محادثاتي» (SellyChat)', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
                const SizedBox(height: 4),
                Text('صفحة جوه Sellybot بيرد منها التاجر وموظفينه على رسايل الواتساب والمسنجر والإنستجرام وتيليجرام من مكان واحد. شغالة على نفس سيرفر Sellybot، ومحتاجتش أي إعداد.',
                    style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6)),
                const SizedBox(height: 6),
                SwitchRow(
                  title: 'مفتوحة لكل المتاجر',
                  sub: 'أي متجر باقته شغالة أو لسه في التجربة المجانية يشوفها في لوحته، أيًّا كانت باقته.',
                  value: all,
                  onChanged: (v) => setState(() => all = v),
                ),
                const SizedBox(height: 10),
                Field(testers, 'متاجر تجرّبها قبل الكل',
                    hint: 'store-slug, another-slug',
                    dir: TextDirection.ltr,
                    helper: 'اكتب اسم المتجر اللي في لينكه (اللي مكتوب رمادي جنب اسمه في «المتاجر»)، ولو أكتر من متجر حط بينهم فاصلة. متجر Sellybot نفسه بيشوفها دايمًا.'),
                const SizedBox(height: 14),
                Field(seats, 'أكبر عدد موظفين للمتجر', keyboard: TextInputType.number, dir: TextDirection.ltr, helper: 'من ١ لـ ٥٠'),
                const SizedBox(height: 14),
                BusyButton('حفظ', onPressed: _save, expand: true),
              ]),
            ),
            CardBox(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                const Text('مين شايفها؟', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
                const SizedBox(height: 6),
                InfoRow('مفتوحة لـ', value: _who(x), bold: true),
                const SizedBox(height: 6),
                Text(_hint(x), style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
              ]),
            ),
            Section(
              key: storesKey,
              title: 'المتاجر اللي بتستخدمها',
              trailing: TextButton(onPressed: reload, child: const Text('تحديث')),
              children: [
                SearchBox(hint: 'اسم المتجر أو لينكه', initial: q, delay: const Duration(milliseconds: 350), onChanged: (v) => _list(search: v)),
                if (listing) const LinearProgressIndicator(minHeight: 2),
                if (rows.isEmpty)
                  CardBox(child: EmptyState(q.trim().isNotEmpty ? 'مفيش متاجر مطابقة للبحث.' : 'لسه محدش بيستخدمها.', icon: '💬'))
                else
                  for (final r in rows) _StoreRow(r),
                PageNav(page: x.i('page', 1), pages: x.i('pages', 1), total: x.i('total'), say: (k) => '${fmt(k)} متجر', onGo: (pg) => _list(toPage: pg)),
              ],
            ),
          ]);
        },
      ),
    );
  }
}

/// one row of «المتاجر اللي بتستخدمها»: the store, its chats, waiting for a reply, employees, the last message
class _StoreRow extends StatelessWidget {
  final Json r;
  const _StoreRow(this.r);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final waiting = r.i('waiting');
    Widget stat(String label, int n, {Color? color}) => Expanded(
          child: Column(children: [
            Text(fmt(n), style: TextStyle(fontWeight: FontWeight.w700, fontSize: 17, color: color)),
            Text(label, style: TextStyle(color: s.muted, fontSize: 12)),
          ]),
        );
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Avatar(r.s('store'), size: 34),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(r.s('store'), style: const TextStyle(fontWeight: FontWeight.w600), textDirection: _auto(r.s('store'))),
              Text(r.s('slug'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
          ),
          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
            Text('آخر رسالة', style: TextStyle(color: s.muted, fontSize: 12)),
            Text(r.s('lastAt').isEmpty ? '—' : ago(r.s('lastAt')), style: const TextStyle(fontSize: 13)),
          ]),
        ]),
        const SizedBox(height: 10),
        Row(children: [
          stat('المحادثات', r.i('chats')),
          stat('مستنية رد', waiting, color: waiting > 0 ? s.warn : null),
          stat('الموظفين', r.i('staff')),
        ]),
      ]),
    );
  }
}

// the web's dir="auto": the first letter decides (a Latin one reads left to right)
TextDirection _auto(String t) {
  final m = RegExp(r'[A-Za-z؀-ۿ]').firstMatch(t);
  return m != null && RegExp(r'[A-Za-z]').hasMatch(m[0]!) ? TextDirection.ltr : TextDirection.rtl;
}
