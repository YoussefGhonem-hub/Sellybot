// /m/team: «الموظفين» (team.js, api/team.ashx → ShopStaff): people who help in the store with what the owner lets them do. They sign in
// at the staff link with a code on WhatsApp and see only their part; the owner stops them at once and sees who did what.
//   GET team.ashx → {on, max, list: [{id, name, phone, perms, active, lastIn, lastAt}], log: [{name, act, ref, at}], from, fail, link}
//   POST {a: on {on} | save {id, name, phone, perms} | stop {id} | start {id} | del {id}} → the same
import 'package:material_ui/material_ui.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import '../catalog/paged_list.dart';
import 'common.dart';

const _perms = {
  'orders': ('🧾', 'الأوردرات بس', 'يشوف الأوردرات ويغيّر حالتها ويطبع البوليصة والفاتورة. من غير إجماليات الفلوس ولا تنزيل بيانات الزباين.'),
  'products': ('📦', 'المنتجات والمخزون', 'يضيف ويعدّل المنتجات والصور والأقسام والكميات.'),
  'returns': ('↩️', 'المرتجعات والتقييمات', 'يرد على طلبات الاسترجاع والاستبدال والتقييمات.'),
  'money': ('📊', 'التقارير والفلوس', 'يشوف أرقام المتجر والتقارير ويراجع صور التحويلات.'),
  'ship': ('🚚', 'الشحن', 'يبعت الأوردرات لشركة الشحن ويطبع البوليصات. من غير مفاتيح الربط.'),
};
const _roles = [
  ('الأوردرات بس', ['orders']),
  ('المخزن', ['products']),
  ('خدمة العملا', ['orders', 'returns']),
  ('الشحن', ['orders', 'ship']),
  ('المحاسب', ['money']),
];
const _act = {
  'order-status': 'غيّر حالة أوردر', 'order-note': 'كتب ملاحظة على أوردر', 'order-ship': 'سجّل رقم بوليصة', 'prod-save': 'حفظ منتج', 'prod-del': 'مسح منتجات', 'prod-dup': 'كرّر منتج',
  'prod-bulk': 'عدّل منتجات مرة واحدة', 'prod-sort': 'رتّب المنتجات', 'stock': 'عدّل الكمية', 'image': 'رفع صورة', 'image-del': 'مسح صورة', 'image-sort': 'رتّب الصور', 'image-alt': 'عدّل وصف صورة',
  'cat-save': 'حفظ قسم', 'cat-del': 'مسح قسم', 'cat-sort': 'رتّب الأقسام', 'cat-products': 'حط منتجات في قسم', 'return-do': 'رد على مرتجع', 'review-do': 'رد على تقييم', 'pay-review': 'راجع صورة تحويل',
  'ship-send': 'بعت لشركة الشحن', 'ship-check': 'راجع قبل الشحن', 'ship-labels': 'طبع بوليصات الشركة', 'ship-pickup': 'طلب المندوب', 'ship-cancel': 'لغى شحنة', 'ship-ask': 'سأل الشركة عن شحنة',
  'ship-drop': 'شال شحنة من القايمة', 'ship-got': 'المرتجع وصل', 'import': 'رفع شيت منتجات', 'video': 'رفع فيديو منتج',
};
const _st = {'new': 'جديد', 'noreply': 'مردّش', 'confirmed': 'متأكد', 'shipped': 'اتشحن', 'out': 'خرج للتوصيل', 'delivered': 'اتسلم', 'cancelled': 'ملغي', 'returned': 'مرتجع'};

/// "confirmed · 12,13" → "← متأكد · #12، #13" (team.js refText)
String _ref(String r) => r.split(' · ').map((x) => _st.containsKey(x) ? '← ${_st[x]}' : RegExp(r'^[\d,]+$').hasMatch(x) ? '#${x.split(',').join('، #')}' : x).join(' · ');

class TeamScreen extends StatefulWidget {
  const TeamScreen({super.key});
  @override
  State<TeamScreen> createState() => _TeamScreenState();
}

class _TeamScreenState extends State<TeamScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  Json? t;

  Future<Json> load() async {
    final r = asJson(await Api.I.get('team.ashx'));
    t = r;
    return r;
  }

  Future<void> call(Json body, [String? done]) async {
    final r = asJson(await Api.I.post('team.ashx', body));
    if (!mounted) return;
    setState(() => t = r);
    key.currentState?.reload();
    if (done != null) toast(context, done);
  }

  Future<void> edit([Json? m]) async {
    final done = await openPage<Json>(context, _MemberEdit(m: m));
    if (done != null && mounted) {
      setState(() => t = done);
      key.currentState?.reload();
    }
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'الموظفين',
        body: LoadView<Json>(key: key, load: load, builder: (context, o, reload) => Items(_items(context, t ?? o))),
      );

  List<Widget> _items(BuildContext context, Json t) {
    final s = Sb.of(context);
    final on = t.b('on');
    final list = t.ls('list');
    final full = list.length >= t.i('max');
    return [
      FormCard(
        title: 'فريق المتجر',
        trailing: Switch(
          value: on,
          onChanged: (v) async {
            try {
              if (!v && list.any((m) => m.b('active')) && !await confirm(context, title: 'تقفل الفريق؟', body: 'اللي داخل هيخرج على طول، ومحدش هيقدر يدخل لحد ما تفتحه تاني.', ok: 'اقفله', danger: true)) return;
              await call({'a': 'on', 'on': v}, v ? 'الفريق اتفتح ✅' : 'الفريق اتقفل');
            } catch (e) {
              if (context.mounted) toast(context, errText(e), error: true);
            }
          },
        ),
        sub: 'ضيف اللي بيساعدوك في المتجر. كل واحد يدخل برقم الواتساب بتاعه وكود بيوصله، ويشوف الحاجات اللي إنت تختارها بس. عمره ما يشوف الإعدادات ولا المفاتيح ولا لينكات الدفع ولا الباقة ولا الفلوس إلا لو اخترتله «التقارير والفلوس». الدخول بيخلص لوحده بعد ${fmt(12)} ساعة.',
        children: on
            ? [
                CopyLine(t.s('link'), label: 'لينك دخول الموظفين'),
                Hint(
                  '${t.s('from') == 'store' ? 'الكود بيوصلهم من رقم واتساب متجرك.' : t.s('from') == 'sellybot' ? 'الكود بيوصلهم من رقم Sellybot، لأن واتساب متجرك مش مربوط.' : '⚠️ الأكواد مش هتوصل: اربط واتساب متجرك الأول.'}${t.s('fail').isNotEmpty ? ' آخر كود ماوصلش: ${t.s('fail')}' : ''}',
                ),
                Align(alignment: AlignmentDirectional.centerStart, child: TextButton.icon(onPressed: () => shareLink(context, t.s('link')), icon: const Icon(Icons.ios_share_rounded, size: 18), label: const Text('ابعت اللينك'))),
              ]
            : [const Hint('وهو مقفول محدش من الفريق يقدر يدخل، واللي داخل بيخرج على طول.')],
      ),
      FormCard(
        title: 'الموظفين',
        trailing: Row(mainAxisSize: MainAxisSize.min, children: [
          Text('${fmt(list.length)} من ${fmt(t.i('max'))}', style: TextStyle(color: s.muted, fontSize: 13)),
          const SizedBox(width: 6),
          FilledButton.icon(onPressed: full ? null : () => edit(), icon: const Icon(Icons.add_rounded, size: 18), label: const Text('ضيف موظف')),
        ]),
        children: [
          if (list.isEmpty) const EmptyState('لسه مفيش حد في الفريق.', icon: '🧑‍💼'),
          for (final m in list) _member(context, m),
        ],
      ),
      FormCard(title: 'مين عمل إيه', children: [
        if (t.ls('log').isEmpty) const Hint('كل حاجة الفريق يعملها هتظهر هنا، وفي سجل كل أوردر باسم اللي عملها.'),
        // 10 a page (the web's «مين عمل إيه» pager); the team itself is never more than 10 (ShopStaff.Max)
        if (t.ls('log').isNotEmpty)
          PagedList(
              items: t.ls('log'),
              gap: 12,
              say: (n) => '${fmt(n)} حركة',
              row: (_, x) => Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text('${x.s('name')}: ${_act[x.s('act')] ?? x.s('act')}', style: const TextStyle(fontWeight: FontWeight.w600)),
                    Text('${x.s('ref').isNotEmpty ? '${_ref(x.s('ref'))} · ' : ''}${dateTime(x.s('at'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                  ])),
      ]),
    ];
  }

  Future<void> shareLink(BuildContext context, String link) => sendText(context, link);

  Widget _member(BuildContext context, Json m) {
    final s = Sb.of(context);
    final active = m.b('active');
    final last = m.s('lastIn').isNotEmpty ? 'آخر دخول ${ago(m.s('lastIn'))}${m.s('lastAt').isNotEmpty && m.s('lastAt') != m.s('lastIn') ? ' · آخر حركة ${ago(m.s('lastAt'))}' : ''}' : 'لسه مادخلش';
    return Opacity(
      opacity: active ? 1 : .6,
      child: Container(
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            Avatar(m.s('name'), size: 38),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(children: [
                  Flexible(child: Text(m.s('name'), style: const TextStyle(fontWeight: FontWeight.w700))),
                  if (!active) Padding(padding: const EdgeInsetsDirectional.only(start: 6), child: Pill('موقوف', color: s.muted)),
                ]),
                Text('${m.s('phone')} · ${m.ss('perms').map((p) => _perms[p]?.$2 ?? p).join('، ')}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                Text(last, style: TextStyle(color: s.muted, fontSize: 12.5)),
              ]),
            ),
          ]),
          const SizedBox(height: 8),
          Btns([
            OutlinedButton.icon(onPressed: () => edit(m), icon: const Icon(Icons.edit_outlined, size: 17), label: const Text('عدّل')),
            if (active)
              BusyButton('وقّفه', ghost: true, onPressed: () async {
                if (!await confirm(context, title: 'توقّف ${m.s('name')}؟', body: 'هيخرج على طول ومش هيقدر يدخل لحد ما ترجّعه.', ok: 'وقّفه', danger: true)) return;
                await call({'a': 'stop', 'id': m.i('id')}, 'اتوقف');
              })
            else
              BusyButton('رجّعه', ghost: true, onPressed: () => call({'a': 'start', 'id': m.i('id')}, 'رجع ✅')),
            IconButton(
              tooltip: 'امسح ${m.s('name')}',
              icon: Icon(Icons.delete_outline_rounded, color: s.err),
              onPressed: () async {
                if (!await confirm(context, title: 'تمسح ${m.s('name')} من الفريق؟', body: 'اللي عمله هيفضل في السجل باسمه.', ok: 'امسحه', danger: true)) return;
                try {
                  await call({'a': 'del', 'id': m.i('id')}, 'اتمسح');
                } catch (e) {
                  if (context.mounted) toast(context, errText(e), error: true);
                }
              },
            ),
          ]),
        ]),
      ),
    );
  }
}

/// the staff link to the share sheet
Future<void> sendText(BuildContext context, String text) async {
  final s = await pickFrom<String>(context, title: 'ابعت لينك الدخول', items: const ['copy', 'share'], label: (v) => v == 'copy' ? '📋 انسخه' : '📤 شاركه');
  if (s == null || !context.mounted) return;
  if (s == 'copy') {
    await copyText(context, text);
  } else {
    await shareText(context, text);
  }
}

class _MemberEdit extends StatefulWidget {
  final Json? m;
  const _MemberEdit({this.m});
  @override
  State<_MemberEdit> createState() => _MemberEditState();
}

class _MemberEditState extends State<_MemberEdit> {
  late final m = widget.m ?? {'id': 0, 'name': '', 'phone': '', 'perms': ['orders']};
  late final name = TextEditingController(text: m.s('name'));
  late final phone = TextEditingController(text: m.s('phone'));
  late final perms = m.ss('perms').toSet();

  @override
  Widget build(BuildContext context) {
    final id = m.i('id');
    return SbPage(
      title: id > 0 ? 'عدّل ${m.s('name')}' : 'موظف جديد',
      body: Items([
        Field(name, 'الاسم (مطلوب)', maxLength: 20),
        Field(phone, 'رقم الواتساب (مطلوب)', hint: '01001234567', helper: 'الكود بيوصله على الرقم ده.', dir: TextDirection.ltr, keyboard: TextInputType.phone),
        const SubHead('دور جاهز'),
        Wrap(spacing: 8, runSpacing: 8, children: [
          for (final r in _roles)
            ChoiceChip(
              label: Text(r.$1),
              selected: r.$2.length == perms.length && r.$2.every(perms.contains),
              onSelected: (_) => setState(() => perms
                ..clear()
                ..addAll(r.$2)),
            ),
        ]),
        const SubHead('يقدر يعمل إيه'),
        for (final e in _perms.entries)
          SwitchRow(title: '${e.value.$1} ${e.value.$2}', sub: e.value.$3, value: perms.contains(e.key), onChanged: (v) => setState(() => v ? perms.add(e.key) : perms.remove(e.key))),
        const Hint('مش هيقدر أبدًا يغيّر إعدادات المتجر أو الشكل أو المفاتيح أو لينكات الدفع، ولا الباقة والإيجار، ولا الفريق، ولا ياخد نسخة من المتجر، ولا يمسح بيانات زبون.'),
        BusyButton(id > 0 ? 'احفظ' : 'ضيفه', expand: true, onPressed: () async {
          final r = asJson(await Api.I.post('team.ashx', {'a': 'save', 'id': id, 'name': name.text.trim(), 'phone': latinDigits(phone.text.trim()), 'perms': perms.toList()}));
          if (!context.mounted) return;
          toast(context, id > 0 ? 'اتحفظ ✅' : 'اتضاف ✅ ابعتله لينك الدخول.');
          Navigator.pop(context, r);
        }),
      ]),
    );
  }
}
