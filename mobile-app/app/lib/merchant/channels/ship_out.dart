// «🚚 شركات الشحن» inside /m/shopify, /m/easyorders and /m/woocommerce (src wc): the web's ship-out.js (CarrierOuter.cs, api/ship-out.ashx). Link Bosta / ShipBlu / J&T /
// Aramex («متجري»'s own link screen, posting to ship-out.ashx), the two switches (ship-prefs), the parcels of this platform's orders with the
// company's reason, «حدّث» (ship-ask), «وقّف المتابعة» (ship-stop), a waybill typed by hand (ship-watch). Shown when the store sees it
// (me.shipOut) and the server says this platform is linked. The parcels come 10 a page from the server (ship-list page=, from 0), like the web.
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../features/wa/widgets.dart' show PageNav;
import '../../ui/kit.dart';
import '../shop/common.dart' show Hint, openPage;
import '../shop/ship_carriers.dart' show CarrierLinkScreen;
import '../shop/ship_size.dart';
import 'common.dart';

const _em = {'bosta': '🔴', 'shipblu': '🔵', 'jt': '🟥', 'aramex': '🟧'};

class ShipOutPart extends StatefulWidget {
  final String src; // shopify | eo | wc (WooCommerce) | zid | salla
  const ShipOutPart({super.key, required this.src});
  @override
  State<ShipOutPart> createState() => _ShipOutPartState();
}

class _ShipOutPartState extends State<ShipOutPart> {
  Json? t;
  List<Json> list = [];
  int total = 0, page = 0, per = 10;   // page: the server's, from 0
  String f = '', err = '';
  final _top = GlobalKey();   // the filters over the parcels: a page turn brings them into view

  String get name => switch (widget.src) { 'shopify' => 'Shopify', 'wc' => 'WooCommerce', 'zid' => 'Zid', 'salla' => 'سلة', _ => 'EasyOrders' };
  /// Zid and سلة write the parcel's number on the order itself
  bool get app => widget.src == 'zid' || widget.src == 'salla';
  bool get on => t != null && t!.m('outer').b(widget.src);
  List<Json> get linked => (t?.ls('list') ?? []).where((k) => k.b('linked') && k.s('soon').isEmpty).toList();

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    if (!Me.I.value.b('shipOut')) return;
    try {
      final d = asJson(await Api.I.get('ship-out.ashx', q: {'src': widget.src}));
      final l = await _get();
      if (!mounted) return;
      setState(() {
        t = d;
        _take(l);
        err = '';
      });
    } catch (e) {
      if (mounted) setState(() => err = errText(e));
    }
  }

  Future<Json> _get() async => asJson(await Api.I.get('ship-out.ashx', q: {'a': 'ship-list', 'src': widget.src, 'f': f, 'page': '$page'}));

  /// a page past the end comes back as the last one
  void _take(Json l) {
    list = l.ls('list');
    total = l.i('total');
    page = l.i('page');
    if (l.i('size') > 0) per = l.i('size');
  }

  /// another page of the parcels (the companies stay as they are)
  Future<void> _turn(int p) async {
    try {
      page = p;
      final l = await _get();
      if (!mounted) return;
      setState(() => _take(l));
      WidgetsBinding.instance.addPostFrameCallback((_) {
        final cx = _top.currentContext, box = cx?.findRenderObject();
        if (cx != null && box is RenderBox && box.attached && box.localToGlobal(Offset.zero).dy < 80) Scrollable.ensureVisible(cx, duration: const Duration(milliseconds: 300));
      });
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<Json> _post(Json body) async => asJson(await Api.I.post('ship-out.ashx', {'src': widget.src, ...body}));

  Future<void> _do(Future<void> Function() job) async {
    try {
      await job();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _link(Json k) async {
    final r = await openPage<Json>(context, CarrierLinkScreen(k: k, api: 'ship-out.ashx'));
    if (r != null) await _load();
  }

  Future<void> _hand() async {
    final order = TextEditingController(), track = TextEditingController();
    var c = linked.first.s('id');
    final go = await showDialog<bool>(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, set) => AlertDialog(
          title: const Text('✍️ تابع شحنة برقم البوليصة'),
          content: Column(mainAxisSize: MainAxisSize.min, children: [
            TextField(controller: order, decoration: InputDecoration(labelText: 'رقم الأوردر أو موبايل الزبون', hintText: widget.src == 'shopify' ? '#1001' : '1234')),
            const SizedBox(height: 10),
            DropdownButtonFormField<String>(
              initialValue: c,
              decoration: const InputDecoration(labelText: 'الشركة'),
              items: [for (final k in linked) DropdownMenuItem(value: k.s('id'), child: Text(k.s('name')))],
              onChanged: (v) => set(() => c = v ?? c),
            ),
            const SizedBox(height: 10),
            TextField(controller: track, textDirection: TextDirection.ltr, decoration: const InputDecoration(labelText: 'رقم البوليصة')),
          ]),
          actions: [
            TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('إلغاء')),
            FilledButton(onPressed: () => Navigator.pop(ctx, true), child: const Text('تابعها')),
          ],
        ),
      ),
    );
    final o = order.text.trim(), tr = track.text.trim();
    order.dispose();
    track.dispose();
    if (go != true || !mounted) return;
    if (o.isEmpty || tr.isEmpty) return toast(context, 'اكتب رقم الأوردر ورقم البوليصة.', error: true);
    await _do(() async {
      await _post({'a': 'ship-watch', 'order': o, 'c': c, 'tracking': tr});
      if (!mounted) return;
      toast(context, 'هنتابعها ✓');
      f = '';
      page = 0;
      await _load();
    });
  }

  Color _tone(BuildContext context, Json x) {
    final s = Sb.of(context);
    if (x.s('state') == 'off') return s.muted;
    switch (x.s('ours')) {
      case 'delivered':
        return s.ok;
      case 'attempt':
      case 'lost':
        return s.err;
      case 'returning':
      case 'returned':
      case 'hold':
        return s.warn;
      default:
        return s.info;
    }
  }

  Widget _card(BuildContext context, Json k) {
    final s = Sb.of(context), set = k.m('set'), id = k.s('id');
    final find = t!.m('outer').l('find').contains(id);
    final head = Row(children: [
      Expanded(child: Text('${_em[id] ?? '🚚'} ${k.s('name')}', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15))),
      k.b('linked')
          ? Pill(k.s('err').isNotEmpty ? 'الربط وقف' : 'مربوط', color: k.s('err').isNotEmpty ? s.err : s.ok)
          : Pill(k.s('soon').isNotEmpty ? 'قريب' : 'مش مربوط'),
    ]);
    final info = [k.s('acc'), if (k.s('last4').isNotEmpty) '••••${k.s('last4')}', if (k.i('open') > 0) '${fmt(k.i('open'))} في الطريق'].where((x) => x.isNotEmpty).join(' · ');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        head,
        const SizedBox(height: 6),
        if (k.s('soon').isNotEmpty)
          Text(k.s('soon'), style: TextStyle(color: s.muted, fontSize: 13))
        else if (!k.b('linked')) ...[
          Text(app ? 'بنتابع الشحنات اللي رقمها مكتوب على طلباتك${find ? '، وبندوّر على الباقي لوحدنا.' : '.'}' : widget.src == 'eo' || widget.src == 'wc' ? (find ? 'بنلاقي شحنات أوردراتك عندها لوحدنا.' : 'بتكتب رقم البوليصة بنفسك، وإحنا نتابعها.') : 'بنتابع الشحنات اللي أبلكيشنها كتب رقمها على أوردراتك.',
              style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
          Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: () => _link(k), child: const Text('اربطها'))),
        ] else ...[
          if (info.isNotEmpty) Text(info, style: TextStyle(color: s.muted, fontSize: 13)),
          if (k.s('err').isNotEmpty) Note(k.s('err'), color: s.err, action: TextButton(onPressed: () => _link(k), child: const Text('اربطه تاني'))),
          SwitchRow(
            title: 'رسالة للزبون لما التسليم يفشل',
            sub: 'من رقم متجرك، يقولنا فيها إيه المشكلة',
            value: set['rescue'] != false,
            onChanged: (v) => _do(() async {
              t = await _post({'a': 'ship-prefs', 'c': id, 'rescue': v});
              if (mounted) setState(() {});
            }),
          ),
          SwitchRow(
            title: 'ابعتلي التنبيهات على الواتساب',
            sub: 'الأبلكيشن بيوصله دايمًا',
            value: set['tell'] != false,
            onChanged: (v) => _do(() async {
              t = await _post({'a': 'ship-prefs', 'c': id, 'tell': v});
              if (mounted) setState(() {});
            }),
          ),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: OutlinedButton(
              onPressed: () => _do(() async {
                final ok = await confirm(context,
                    title: 'تفصل ${k.s('name')}؟',
                    body: 'الربط ده بتاع متجرك كله، فلو عندك «متجري» أو Shopify وEasyOrders مع بعض هيتفصل عندهم كمان.${k.i('open') > 0 ? ' وعندك ${fmt(k.i('open'))} شحنة في الطريق مش هنعرف حالتها بعد كده.' : ''}',
                    ok: 'افصلها',
                    danger: true);
                if (!ok) return;
                await _post({'a': 'ship-unlink', 'c': id});
                if (mounted) toast(this.context, 'اتفصلت.');
                await _load();
              }),
              child: const Text('افصلها'),
            ),
          ),
        ],
      ]),
    );
  }

  Widget _row(BuildContext context, Json x) {
    final s = Sb.of(context), live = x.s('state') == 'live', phone = x.s('phone');
    final why = x.s('reason');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Expanded(child: Text('أوردر ${x.s('name')}${x.s('customer').isNotEmpty ? ' · ${x.s('customer')}' : ''}', style: const TextStyle(fontWeight: FontWeight.w700))),
          Pill(x.s('text'), color: _tone(context, x)),
        ]),
        if (why.isNotEmpty && ['attempt', 'returning', 'returned'].contains(x.s('ours')))
          Padding(padding: const EdgeInsets.only(top: 4), child: Text('السبب: $why${x.i('attempts') > 0 ? ' · المحاولة ${fmt(x.i('attempts'))}' : ''}')),
        if (x.mOrNull('size') != null) Padding(padding: const EdgeInsets.only(top: 4), child: Text(shipSizeLine(x.m('size'), x.s('cName')), style: TextStyle(color: s.warn))),
        Padding(
          padding: const EdgeInsets.only(top: 4),
          child: Text('${_em[x.s('c')] ?? '🚚'} ${x.s('cName')} · ${x.s('tracking')}${x.s('last').isNotEmpty ? ' · ${ago(x.s('last'))}' : ''}', style: TextStyle(color: s.muted, fontSize: 12.5)),
        ),
        Wrap(spacing: 6, children: [
          if (live)
            TextButton(
                onPressed: () => _do(() async {
                      await _post({'a': 'ship-ask', 'id': x.i('id')});
                      if (mounted) toast(this.context, 'اتحدّثت ✓');
                      await _load();
                    }),
                child: const Text('🔄 حدّث')),
          if (phone.isNotEmpty) TextButton(onPressed: () => goTo(context, '/m/crm/$phone'), child: const Text('👤 ملف الزبون')),
          if (live)
            TextButton(
                onPressed: () => _do(() async {
                      final ok = await confirm(context, title: 'توقّف متابعة الشحنة دي؟', body: 'مش هنسأل عنها تاني، ومش هيوصلك عنها تنبيهات. بتفضل في القايمة.', ok: 'وقّفها', danger: true);
                      if (!ok) return;
                      await _post({'a': 'ship-stop', 'id': x.i('id')});
                      await _load();
                    }),
                child: const Text('وقّف المتابعة')),
        ]),
      ]),
    );
  }

  @override
  Widget build(BuildContext context) {
    if (!Me.I.value.b('shipOut')) return const SizedBox.shrink();
    final s = Sb.of(context);
    if (err.isNotEmpty) return Panel(icon: '🚚', title: 'شركات الشحن', children: [Note(err, color: s.err)]);
    if (t == null || !on) return const SizedBox.shrink();
    final o = t!.m('outer'), finds = (t!.ls('list')).where((k) => o.l('find').contains(k.s('id'))).map((k) => k.s('name')).join(' و');
    return Panel(
      icon: '🚚',
      title: 'شركات الشحن',
      sub: 'اربط حسابك على شركة الشحن، وإحنا نتابع شحنات أوردرات $name بتاعتك. لو التسليم فشل بنقولك السبب على الواتساب، ونبعت للزبون رسالة يقولنا فيها إيه المشكلة، ولو ردّ بنبعتلك ردّه.',
      children: [
        if (!o.b('whatsapp'))
          Note('التنبيهات ورسالة الزبون بيطلعوا من رقم واتساب متجرك، وهو مش مربوط دلوقتي.', icon: '⚠️', color: s.warn, action: TextButton(onPressed: () => goTo(context, '/m/wa'), child: const Text('اربطه'))),
        Hint(app
            ? 'أول ما الطلب يتشحن على $name بناخد رقم التتبع اللي مكتوب عليه لوحدنا، لو الشحنة مع شركة من اللي تحت. ولو مفيش رقم بندوّر على الشحنة عند $finds، أو اكتب رقم البوليصة تحت.'
            : widget.src == 'shopify'
            ? '🔎 بنلاقي الشحنة لوحدنا من رقم التتبع اللي أبلكيشن شركة الشحن بيكتبه على الأوردر في Shopify.'
            : '🔎 أول ما الأوردر يبقى «${widget.src == 'wc' ? 'اتشحن» أو «خرج للتوصيل' : 'في الشحن'}» على $name بندوّر على شحنته عند $finds لوحدنا. J&T وأرامكس: اكتب رقم البوليصة بنفسك.'),
        for (final k in t!.ls('list')) _card(context, k),
        if (linked.isNotEmpty) OutlinedButton(onPressed: _hand, child: const Text('✍️ تابع شحنة برقم البوليصة')),
        if (linked.isNotEmpty) ShipSizeEntry(src: widget.src),   // «📏 حجم الشحنات»
        Wrap(key: _top, spacing: 6, children: [
          for (final c in [('', 'كل الشحنات'), ('look', 'محتاجة تبص${o.i('look') > 0 ? ' (${fmt(o.i('look'))})' : ''}'), ('open', 'في الطريق${o.i('open') > 0 ? ' (${fmt(o.i('open'))})' : ''}')])
            ChoiceChip(
                label: Text(c.$2),
                selected: f == c.$1,
                onSelected: (_) {
                  setState(() {
                    f = c.$1;
                    page = 0;
                  });
                  _load();
                }),
        ]),
        if (list.isEmpty)
          Text(linked.isEmpty ? 'اربط شركة الشحن الأول، وشحناتك هتظهر هنا.' : (f.isEmpty ? 'لسه مفيش شحنات بنتابعها. أول ما أوردر يتشحن هيظهر هنا.' : 'مفيش شحنات هنا.'),
              style: TextStyle(color: s.muted))
        else ...[
          for (final x in list) _row(context, x),
          PageNav(page: page + 1, pages: (total / per).ceil().clamp(1, 1 << 30), total: total, per: per, say: (n) => '${fmt(n)} شحنة', onGo: (k) => _turn(k - 1)),
        ],
      ],
    );
  }
}
