// One order (sell.js openOrder): what's in it and its totals, the payment, the customer and their earlier orders, the notes, the history,
// the delivery day, who delivers it, the shipping company's card, the card payment; and its buttons (the next statuses, «📦 بيتجهز»,
// edit, partial delivery, print). Opening it marks it seen (GET order does).
//   GET  order {id}                 POST order-note {id, note}     POST self-pick {id, i}     POST aff-order {order, id} («المسوّقين»)
import 'dart:typed_data';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../core/me.dart';
import '../../ui/kit.dart';
import 'actions.dart';
import 'card.dart';
import 'common.dart';
import 'edit.dart';
import 'print.dart';
import 'ship.dart';
import 'talk.dart';

class OrderScreen extends StatefulWidget {
  final int id;
  const OrderScreen({super.key, required this.id});
  @override
  State<OrderScreen> createState() => _OrderScreenState();
}

class _OrderScreenState extends State<OrderScreen> {
  Json? o;
  Object? err;
  final staff = TextEditingController();
  final cardKey = GlobalKey<CardSectionState>();

  @override
  void initState() {
    super.initState();
    _load(first: true);
  }

  @override
  void dispose() {
    staff.dispose();
    super.dispose();
  }

  Future<void> _load({bool first = false}) async {
    try {
      final r = await Future.wait([Api.I.get('shop.ashx', q: {'a': 'order', 'id': '${widget.id}'}), ShopState.I.load(), ShopState.I.geo()]);
      final d = asJson(r[0]);
      if (!mounted) return;
      setState(() {
        o = d;
        err = null;
        if (first) staff.text = d.s('staff');
      });
      // it was new to the owner: the server marked it seen, the counts follow
      if (first && !d.b('seen')) {
        ShopState.I.refresh();
        Badges.I.refresh();
      }
    } catch (e) {
      if (!mounted) return;
      setState(() => err = e);
      if (o != null) toast(context, errText(e), error: true);
    }
  }

  /// after something changed it (SB.reload + the order again)
  Future<void> _again() async {
    await _load();
    cardKey.currentState?.load();
  }

  Future<void> _to(String s) async {
    if (await setStatus(context, [widget.id], s)) await _again();
  }

  Future<void> _prep(bool on) async {
    if (await prepSet(context, [widget.id], on)) await _again();
  }

  Future<void> _edit() async {
    final o = this.o;
    if (o == null) return;
    final saved = await Navigator.of(context, rootNavigator: true).push<bool>(MaterialPageRoute(builder: (_) => OrderEditScreen(o: o)));
    if (saved == true) await _again();
  }

  @override
  Widget build(BuildContext context) {
    final o = this.o;
    return SbPage(
      title: o == null ? 'أوردر' : 'أوردر #${o.i('no')}',
      actions: [
        if (o != null)
          PopupMenuButton<String>(
            tooltip: 'اطبع',
            icon: const Icon(Icons.print_rounded),
            onSelected: (k) => printPage(context, k, [widget.id]),
            itemBuilder: (_) => const [PopupMenuItem(value: 'label', child: Text('بوليصة')), PopupMenuItem(value: 'invoice', child: Text('فاتورة'))],
          ),
      ],
      body: o == null
          ? (err != null ? ErrorState(message: errText(err!), onRetry: _load) : const Center(child: CircularProgressIndicator()))
          : RefreshIndicator(onRefresh: _again, child: _body(o)),
    );
  }

  Widget _body(Json o) {
    final s = Sb.of(context);
    return Items([
      _head(s, o),
      _customer(s, o),
      _products(s, o),
      ?_foot(o),
      ..._pay(s, o),
      CardSection(key: cardKey, id: widget.id, again: _load),
      ?_preorder(o),
      if (o.s('note').isNotEmpty) Box(title: 'ملاحظة الزبون', children: [Text(o.s('note'))]),
      Box(title: 'ملاحظاتك إنت', children: [
        Field(staff, '', hint: 'محدش بيشوفها غيرك', multiline: true, maxLength: 1000),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: BusyButton('احفظ الملاحظة', ghost: true, done: 'اتحفظت ✅', onPressed: () async {
            await Api.I.post('shop.ashx', {'a': 'order-note', 'id': widget.id, 'note': staff.text.trim()});
          }),
        ),
      ]),
      ..._day(o),
      ?_self(s, o),
      ?_aff(s, o),
      ShipCard(o: o, again: _again),
      Expand(
        title: 'كل اللي حصل في الأوردر',
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          for (final x in o.ls('log'))
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 5),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(x.s('what'), style: const TextStyle(fontWeight: FontWeight.w600)),
                Hint('${logWho[x.s('who')] ?? x.s('who')} · ${dateTime(x.s('at'))}'),
              ]),
            ),
        ]),
      ),
      Hint('اتعمل ${dateTime(o.s('at'))}\n${o.s('channel') == 'owner' ? 'أوردر يدوي: إنت ضفته' : srcOf(o.s('channel'))}${o.s('src').isNotEmpty && !botChannel(o.s('channel')) ? '\nالمصدر: ${o.s('src')}' : ''}'),
    ]);
  }

  /// the web's pane foot: «عدّل الأوردر» until it's delivered, cancelled or returned; «تسليم جزئي» while it's out
  Widget? _foot(Json o) {
    final st = o.s('status');
    if (['delivered', 'cancelled', 'returned'].contains(st)) return null;
    return Buttons([
      OutlinedButton.icon(onPressed: _edit, icon: const Icon(Icons.edit_rounded, size: 18), label: const Text('عدّل الأوردر')),
      if (st == 'shipped' || st == 'out')
        OutlinedButton(
          onPressed: () async {
            if (await partialDelivery(context, o)) await _again();
          },
          child: const Text('تسليم جزئي'),
        ),
    ]);
  }

  // ---------- the status and its buttons ----------
  Widget _head(Sb s, Json o) {
    final st = o.s('status'), next = nextOf[st] ?? const [];
    final conf = o.mOrNull('confirm');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          StatusPill(st, prep: o.b('prep')),
          const SizedBox(width: 8),
          Expanded(child: Hint(agoAr(o.s('at')))),
          Text(egp(o.n('total')), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
        ]),
        const SizedBox(height: 10),
        Buttons([
          for (var i = 0; i < next.length; i++) ...[
            if (i == 1 && st == 'confirmed') OutlinedButton(onPressed: () => _prep(!o.b('prep')), child: Text(o.b('prep') ? 'شيل «بيتجهز»' : '📦 بيتجهز')),
            if (i == 0)
              FilledButton(onPressed: () => _to(next[i]), child: Text(doLabel[next[i]] ?? next[i]))
            else if (next[i] == 'cancelled' || next[i] == 'returned')
              OutlinedButton(
                style: OutlinedButton.styleFrom(foregroundColor: s.err, side: BorderSide(color: s.err.withValues(alpha: .5))),
                onPressed: () => _to(next[i]),
                child: Text(doLabel[next[i]] ?? next[i]),
              )
            else
              OutlinedButton(onPressed: () => _to(next[i]), child: Text(doLabel[next[i]] ?? next[i])),
          ],
        ]),
        if (o.b('prep') && st == 'confirmed') ...[const SizedBox(height: 8), const Hint('الزبون بيشوف «بنجهّزه» لما يدوّر على طلبه.')],
        if (o.s('risk').isNotEmpty) ...[const SizedBox(height: 8), Risk(o.s('risk'))],
        if (o.b('dup')) ...[const SizedBox(height: 8), const Risk('نفس الزبون طلب نفس الحاجة قبلها بشوية. ممكن يكون متكرر.')],
        if (o.s('reason').isNotEmpty) ...[const SizedBox(height: 8), Hint('السبب: ${o.s('reason')}')],
        if (conf != null) ...[const SizedBox(height: 8), Hint('${_confirmText(conf)}${conf.s('note').isNotEmpty ? ' (${conf.s('note')})' : ''}')],
      ]),
    );
  }

  /// the WhatsApp confirmation (ShopHooks.ConfirmOf): its row stays "pending" after the reminder and the alert
  String _confirmText(Json k) {
    final p = k.s('status') == 'pending', to = k.s('alertTo').split(' · ').first;
    if (p && k.s('alertedAt').isNotEmpty) return 'مردّش حتى بعد التذكير${to == 'انت' ? '، ووصلك تنبيه تكلّمه' : to.isNotEmpty ? '، واتبلّغ $to يكلّمه' : ''}';
    if (p && k.s('remindedAt').isNotEmpty) return 'ذكّرناه ومستنيين رده';
    return const {
          'confirmed': 'الزبون أكّد على واتساب',
          'cancelled': 'الزبون لغى على واتساب',
          'sent': 'رسالة التأكيد اتبعتت ومستنيين رده',
          'pending': 'رسالة التأكيد اتبعتت ومستنيين رده',
          'noreply': 'مردّش على رسالة التأكيد',
          'failed': 'رسالة التأكيد ماوصلتش',
        }[k.s('status')] ??
        'رسالة التأكيد: ${k.s('status')}';
  }

  // ---------- the customer ----------
  Widget _customer(Sb s, Json o) {
    final first = o.s('name').split(' ').first;
    final hello = 'أهلًا $first، معاك ${ShopState.I.name}. بخصوص أوردرك رقم ${o.i('no')} بقيمة ${fmt(o.n('total'), 2)} ج.';
    final before = o.i('before');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(o.s('name'), style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700)),
        Ltr(o.s('phone'), style: const TextStyle(fontSize: 15)),
        if (o.s('phone2').isNotEmpty) Ltr(o.s('phone2'), style: const TextStyle(fontSize: 15)),
        if (before > 0)
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: TextButton(
              style: TextButton.styleFrom(padding: EdgeInsets.zero, visualDensity: VisualDensity.compact),
              onPressed: () => context.push('/m/orders?st=&q=${Uri.encodeComponent(o.s('phone'))}'),
              child: Text('طلب منك قبل كده ${plural(before, 'مرة', 'مرتين', 'مرات', 'مرة')}'),
            ),
          ),
        const SizedBox(height: 6),
        Buttons([
          // «💬 كلّمه في محادثاتي» (sell.js SB.talk): the same first line as the WhatsApp button, in the reply box
          if (inboxOn()) TalkButton(o.s('phone'), text: hello),
          OutlinedButton.icon(onPressed: () => openWhatsApp(context, o.s('phone'), hello), icon: const Icon(Icons.chat_rounded, size: 18), label: const Text('واتساب')),
          OutlinedButton.icon(onPressed: () => openUrl(context, 'tel:${o.s('phone')}'), icon: const Icon(Icons.call_rounded, size: 18), label: const Text('اتصل')),
          if (Me.I.can('crm')) OutlinedButton.icon(onPressed: () => context.push('/m/customer?phone=${waNumber(o.s('phone'))}'), icon: const Icon(Icons.person_rounded, size: 18), label: const Text('ملف الزبون')),
        ]),
        const SizedBox(height: 10),
        const Text('العنوان', style: TextStyle(fontWeight: FontWeight.w700)),
        Text(o.s('addressText')),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: TextButton.icon(
            onPressed: () => copyText(context, '${o.s('name')}\n${o.s('phone')}${o.s('phone2').isNotEmpty ? '\n${o.s('phone2')}' : ''}\n${o.s('addressText')}', 'العنوان اتنسخ'),
            icon: const Icon(Icons.copy_rounded, size: 18),
            label: const Text('انسخ العنوان'),
          ),
        ),
      ]),
    );
  }

  // ---------- what's in it ----------
  Widget _products(Sb s, Json o) {
    Widget row(String a, String b, {bool big = false}) => Padding(
          padding: const EdgeInsets.symmetric(vertical: 2),
          child: Row(children: [
            Expanded(child: Text(a, style: TextStyle(fontWeight: big ? FontWeight.w700 : FontWeight.w400, fontSize: big ? 15.5 : 14))),
            Text(b, style: TextStyle(fontWeight: big ? FontWeight.w700 : FontWeight.w600, fontSize: big ? 15.5 : 14)),
          ]),
        );
    final offers = o.l('offers').map((x) => x is Map ? (x['n'] is List ? (x['n'] as List).firstOrNull?.toString() ?? '' : x['n']?.toString() ?? '') : '').where((x) => x.isNotEmpty).toList();
    final ex = o.m('ex');
    return Box(title: 'المنتجات', children: [
      for (final l in o.ls('lines'))
        Padding(
          padding: const EdgeInsets.symmetric(vertical: 6),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            PicThumb(l.s('img'), size: 48),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(l.s('name'), style: const TextStyle(fontWeight: FontWeight.w600)),
                if ([l.s('opts'), l.s('x'), l.s('sku')].any((x) => x.isNotEmpty))
                  Hint([l.s('opts'), if (l.s('x').isNotEmpty) 'كتب: ${l.s('x')}', l.s('sku')].where((x) => x.isNotEmpty).join(' · ')),
                Text.rich(TextSpan(children: [
                  TextSpan(text: '${fmt(l.i('q'))} × '),
                  if (l.n('full') > l.n('price')) TextSpan(text: '${fmt(l.n('full'), 2)} ', style: TextStyle(decoration: TextDecoration.lineThrough, color: s.muted)),
                  TextSpan(text: fmt(l.n('price'), 2)),
                ])),
              ]),
            ),
            Text(egp(l.n('price') * l.i('q') - l.n('off')), style: const TextStyle(fontWeight: FontWeight.w700)),
          ]),
        ),
      const Divider(),
      row('المنتجات', egp(o.n('sub'))),
      if (o.n('off') > 0) row('الخصم${o.s('coupon').isNotEmpty ? ' (كود ${o.s('coupon')})' : offers.isNotEmpty ? ' (${offers.join('، ')})' : ''}', '−${egp(o.n('off'))}'),
      // «بيتحدد مع التأكيد» (ship.mode "ask", sell.js): the customer ordered with no shipping in the total
      row('الشحن', ex.has('branch') ? 'استلام من المحل' : o.n('ship') > 0 ? egp(o.n('ship')) : ex.b('ask') ? 'بيتحدد مع التأكيد' : 'مجاني'),
      if (!ex.has('branch') && o.n('ship') == 0 && ex.b('ask'))
        Padding(padding: const EdgeInsets.only(bottom: 6), child: Text('الزبون طلب والشحن مش محسوب. قوله السعر وانت بتأكد، واكتبه من «عدّل الأوردر» عشان يدخل في الإجمالي.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5))),
      for (final f in o.l('fees').whereType<List>())
        row(f.length > 1 && f[1] is List && (f[1] as List).isNotEmpty ? '${(f[1] as List).first}' : '', f.length > 2 && (f[2] is num) && (f[2] as num) > 0 ? egp(f[2] as num) : 'مجاني'),
      row(o.n('paid') > 0 ? 'الإجمالي' : 'المطلوب من الزبون', egp(o.n('total')), big: true),
      if (o.n('paid') > 0) ...[row('وصلك', '−${egp(o.n('paid'))}'), row('الباقي عليه', egp(o.n('due')), big: true)],
      if (o.n('refund') > 0) row('رجع للزبون', egp(o.n('refund'))),
    ]);
  }

  // ---------- how it's paid, what is special about it, what came back ----------
  List<Widget> _pay(Sb s, Json o) {
    final ex = o.m('ex'), b = ex.mOrNull('branch'), r = ex.mOrNull('recv');
    final ps = o.s('ps'), dep = o.n('dep'), pend = dep > 0 && ps != 'paid';
    final gift = o.l('fees').whereType<List>().any((f) => f.isNotEmpty && f.first == 'gift');
    final out = <Widget>[];
    if ((dep > 0 || o.s('pay') != 'cod' || o.n('paid') > 0) && !isCardOrder(o)) {
      out.add(Box(
        title: 'الدفع: ${o.s('payName')}',
        trailing: ps == 'paid'
            ? Pill('وصل', color: s.ok)
            : ps == 'sent'
                ? Pill('راجع الصورة', color: s.warn)
                : ps == 'bad'
                    ? Pill('مش مظبوط', color: s.err)
                    : pend
                        ? Pill('مستني التحويل', color: s.muted)
                        : null,
        children: [
          if (dep > 0)
            Text('${dep < o.n('total') ? 'عربون' : 'المبلغ'}: ${egp(dep)}${o.n('paid') > 0 ? ' · وصلك ${egp(o.n('paid'))}' : ''}${o.n('due') > 0 && o.n('due') < o.n('total') ? ' · الباقي عند الاستلام ${egp(o.n('due'))}' : ''}'),
          if (o.s('proof').isNotEmpty) ...[const SizedBox(height: 8), _Proof(url: o.s('proof'))],
          if (pend && (ps == 'sent' || ps == 'wait' || ps == 'bad') && !['cancelled', 'returned'].contains(o.s('status'))) ...[
            const SizedBox(height: 8),
            Buttons([
              FilledButton(
                onPressed: () async {
                  if (await payReview(context, o, true)) await _again();
                },
                child: const Text('التحويل وصل'),
              ),
              if (ps == 'sent')
                OutlinedButton(
                  onPressed: () async {
                    if (await payReview(context, o, false)) await _again();
                  },
                  child: const Text('مش مظبوط'),
                ),
            ]),
          ],
        ],
      ));
    }
    if (b != null || r != null || ex.s('gift').isNotEmpty || gift) {
      out.add(CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          if (b != null) ...[Text('🛍️ استلام من ${b.s('n')}', style: const TextStyle(fontWeight: FontWeight.w700)), Hint(b.s('ad'))],
          if (r != null) Wrap(crossAxisAlignment: WrapCrossAlignment.center, children: [Text('👤 المستلم: ${r.s('n')} ', style: const TextStyle(fontWeight: FontWeight.w700)), Ltr(r.s('p').replaceFirst(RegExp(r'^20'), '0'))]),
          if (gift) ...[const Text('🎁 تغليف هدية', style: TextStyle(fontWeight: FontWeight.w700)), if (ex.s('gift').isNotEmpty) Text('«${ex.s('gift')}»')],
        ]),
      ));
    }
    final rets = o.ls('returns');
    if (rets.isNotEmpty) {
      out.add(Box(
        title: 'المرتجعات',
        trailing: TextButton(onPressed: () => context.push('/m/returns'), child: const Text('افتحها')),
        children: [
          for (final x in rets)
            Text('${x.s('kind') == 'exchange' ? 'استبدال' : 'استرجاع'}: ${x.ls('items').map((i) => '${i.s('n')} × ${fmt(i.i('q'))}').join('، ')}${x['refund'] != null && x.s('kind') == 'return' ? ' · رجع ${egp(x.n('refund'))}' : ''}'),
        ],
      ));
    }
    return out;
  }

  // ---------- a pre-order, and where each line is taken from (cat.js SB.catOrder) ----------
  Widget? _preorder(Json o) {
    final x = o.mOrNull('cat');
    if (x == null) return null;
    String nm(Object v) {
      final l = o.ls('lines').where((y) => '${y.i('v')}' == '$v').firstOrNull;
      return l == null ? '' : '${l.s('name')}${l.s('opts').isNotEmpty ? ' (${l.s('opts')})' : ''}';
    }

    final pre = x.ls('pre'), at = x.m('at');
    if (pre.isEmpty && at.isEmpty) return null;
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (pre.isNotEmpty) ...[
          const Text('حجز مسبق', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
          for (final r in pre) Text('${nm(r.i('v'))} × ${fmt(r.i('q'))}: ${r.s('state') == 'wait' ? 'مستني البضاعة، متوقع يوم ${dayAr(r.s('day'))}' : 'وصل ومحجوز للأوردر ده'}'),
          if (pre.any((r) => r.s('state') == 'wait')) const Hint('ماتشحنوش غير لما كل حاجة توصل. لما توصل، الزبون بيوصله رسالة.'),
        ],
        if (at.isNotEmpty) ...[
          if (pre.isNotEmpty) const SizedBox(height: 12),
          const Text('هتجهّزه منين', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
          for (final e in at.entries)
            Text('${nm(e.key)}: ${(e.value is List ? e.value as List : const []).whereType<List>().map((z) => 'خد ${fmt(z.length > 1 && z[1] is num ? z[1] as num : 0)} من ${z.isNotEmpty ? z[0] : ''}').join('، ')}'),
        ],
      ]),
    );
  }

  // ---------- the delivery day and the company the customer chose (ship2.js SB.dayCard) ----------
  List<Widget> _day(Json o) {
    final ex = o.m('ex');
    final car = ex.mOrNull('car');
    return [
      if (ex.s('day').isNotEmpty)
        Box(
          title: '📅 يوم التوصيل',
          trailing: Text(deliveryDay(ex.s('day'), ex.s('dpart')), style: const TextStyle(fontWeight: FontWeight.w700)),
          children: const [Hint('الزبون اختاره وهو بيطلب، وبيظهر على البوليصة ورسالة التأكيد.')],
        ),
      if (car != null && car.s('n').isNotEmpty && !ex.has('branch'))
        Box(
          title: '🚚 الزبون اختار',
          trailing: Text(car.s('n'), style: const TextStyle(fontWeight: FontWeight.w700)),
          children: [if (car.s('d').isNotEmpty) Hint('المدة اللي شافها: ${car.s('d')} يوم')],
        ),
    ];
  }

  // ---------- «المسوّقين»: who brought it (aff.js SB.affCard); the owner picks one for an order that came without the link ----------
  Widget? _aff(Sb s, Json o) {
    final f = o.mOrNull('aff');
    if (f == null) return null;
    final c = f.mOrNull('cur'), list = f.ls('list');
    final st = c == null ? '' : c.s('st');
    return Box(
      title: '🤝 المسوّق',
      trailing: Text(c?.s('name') ?? 'مفيش', style: TextStyle(fontWeight: FontWeight.w700, color: c == null ? s.muted : null)),
      children: [
        if (c != null) Hint('${c.s('how') == 'hand' ? 'إنت حطّيته' : 'جه من لينكه'} · ${c.s('rule')} · العمولة ${st == 'void' ? 'اتشالت' : '${money(c.n('amt'))}${st == 'earned' ? ' (اتحسبت)' : ' لما يتسلّم'}'}'),
        if (f.b('on') && list.isNotEmpty) ...[
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: OutlinedButton(
              onPressed: () async {
                final items = <(int, String)>[(0, 'مفيش مسوّق'), for (final x in list) (x.i('id'), '${x.s('name')} (${x.s('code')})')];
                final cur = items.where((x) => x.$1 == (c?.i('id') ?? 0)).firstOrNull;
                final r = await pickFrom<(int, String)>(context, title: 'المسوّق', items: items, label: (x) => x.$2, selected: cur);
                if (r == null || r.$1 == (c?.i('id') ?? 0)) return;
                try {
                  await Api.I.post('shop.ashx', {'a': 'aff-order', 'order': widget.id, 'id': r.$1});
                  await _again();
                  if (mounted) toast(context, 'اتحفظ ✅');
                } catch (e) {
                  if (mounted) toast(context, errText(e), error: true);
                }
              },
              child: Text(c == null ? 'اختار مسوّق' : 'غيّر المسوّق'),
            ),
          ),
          Hint('لو الأوردر جه عن طريق مسوّق بس من غير لينكه (واتساب أو تليفون)، اختاره هنا.'),
        ],
      ],
    );
  }

  // ---------- «بوصّل بنفسي»: who delivers it (deliver.js SB.selfOrder) ----------
  Widget? _self(Sb s, Json o) {
    final self = ShopState.I.ship2('self');
    final who = self.ls('who').where((w) => w.s('n').isNotEmpty).toList();
    final on = self.b('on') && who.isNotEmpty;
    final ex = o.m('ex'), by = ex.mOrNull('by');
    if (!(on || by != null) || ex.has('branch') || o.s('tracking').isNotEmpty || o.s('carrier').isNotEmpty || RegExp('cancelled|returned').hasMatch(o.s('status'))) return null;
    final done = o.s('status') == 'delivered';
    bool same(Json w) => by != null && by.s('n') == w.s('n') && by.s('p') == w.s('p');
    return Box(
      title: '🛵 مين هيوصّله؟',
      trailing: by != null ? Text(by.s('n'), style: const TextStyle(fontWeight: FontWeight.w700)) : null,
      children: [
        if (done || !on)
          (by != null ? Ltr(by.s('p'), style: TextStyle(color: s.muted)) : const SizedBox.shrink())
        else ...[
          Wrap(spacing: 8, runSpacing: 8, children: [
            for (var i = 0; i < who.length; i++)
              ChoiceChip(
                label: Text(who[i].s('n')),
                selected: same(who[i]),
                showCheckmark: false,
                onSelected: (_) async {
                  try {
                    await Api.I.post('shop.ashx', {'a': 'self-pick', 'id': widget.id, 'i': i});
                    await _again();
                    if (mounted) toast(context, 'اتحفظ ✅');
                  } catch (e) {
                    if (mounted) toast(context, errText(e), error: true);
                  }
                },
              ),
          ]),
          const SizedBox(height: 6),
          Hint(by != null ? 'الزبون بيشوف اسمه ورقمه لما الأوردر يخرج.' : 'لو ماخترتش، أول واحد في القايمة هو اللي هيظهر للزبون لما الأوردر يخرج.'),
        ],
      ],
    );
  }
}

/// the customer's picture of the transfer, loaded with the sign-in (it may be private); a tap shows it big
class _Proof extends StatefulWidget {
  final String url;
  const _Proof({required this.url});
  @override
  State<_Proof> createState() => _ProofState();
}

class _ProofState extends State<_Proof> {
  Uint8List? img;
  bool failed = false;
  @override
  void initState() {
    super.initState();
    Api.I.bytes(widget.url).then((r) {
      if (mounted) setState(() => img = Uint8List.fromList(r.bytes));
    }).catchError((_) {
      if (mounted) setState(() => failed = true);
    });
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    if (failed) return TextButton.icon(onPressed: () => openUrl(context, widget.url), icon: const Icon(Icons.image_rounded), label: const Text('افتح صورة التحويل'));
    if (img == null) return const SizedBox(height: 120, child: Center(child: CircularProgressIndicator()));
    return GestureDetector(
      onTap: () => showDialog(
        context: context,
        builder: (c) => Dialog(
          insetPadding: const EdgeInsets.all(12),
          child: InteractiveViewer(child: Image.memory(img!, fit: BoxFit.contain)),
        ),
      ),
      child: ClipRRect(
        borderRadius: BorderRadius.circular(12),
        child: Container(color: s.soft, constraints: const BoxConstraints(maxHeight: 260), child: Image.memory(img!, fit: BoxFit.contain, semanticLabel: 'صورة التحويل')),
      ),
    );
  }
}
