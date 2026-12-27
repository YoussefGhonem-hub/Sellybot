// Phase 4: one store, admin.html's store window (openStore) as a page. GET superadmin.ashx?action=store&id=, plus GET stores for the
// plans and the merchant's other stores (the web keeps both from its list), and GET plans for the dollar rate (the limit's hint).
//   on top:   «💬 افتح الشات», «📱 ابعتله من رقم Sellybot» (store-wa), «💬 كلّمه من موبايلك» (wa.me), «🔑 ادخل كصاحب المتجر» (store-login, then dashboard.html in the app's web view),
//             «🗑️ حذف المتجر» (store-wipe shows what goes, the slug typed to confirm, store-delete)
//   tabs:     💎 الاشتراك (subscribe with the server's changes[], next-cancel, subscription-cancel) · 📊 الاستهلاك ·
//             🧾 السجل (requests and payments by month, subscription-delete) · ✏️ البيانات (store-update, store-password) · 🎧 التذاكر
//   ?tab=plan|usage|history|data|tickets picks the first tab.
//   «السجل» and «التذاكر» show 10 a page (the web's data-hpg and sdTickets; one store's lists, so they page here); the page stays
//   after a reload (a payment wiped, a ticket answered).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/config.dart';
import '../../core/live.dart';
import '../../ui/kit.dart';
import '../../ui/web_screen.dart';
import '../shops/page_top.dart';
import '../wa/widgets.dart' show PageNav;
import 'widgets.dart';

class StoreScreen extends StatefulWidget {
  final int id;
  final String tab;
  const StoreScreen({super.key, required this.id, required this.tab});
  @override
  State<StoreScreen> createState() => _StoreScreenState();
}

/// the store (GET store), the plans and every store (GET stores), the dollar rate (GET plans; 50 like the web when it can't be read)
class _Data {
  final Json d;
  final List<Json> stores, plans;
  final double usdRate;
  _Data(this.d, this.stores, this.plans, this.usdRate);
  Json get s => d.m('store');
}

int _tabIndex(String t) {
  switch (t) {
    case 'usage':
      return 1;
    case 'history':
    case 'hist':
      return 2;
    case 'data':
    case 'edit':
      return 3;
    case 'tickets':
    case 'tk':
      return 4;
  }
  return 0;
}

Future<Json> _soft(Future<Json> f) async {
  try {
    return await f;
  } catch (_) {
    return <String, dynamic>{};
  }
}

TextStyle _muted(BuildContext c, [double size = 13]) => TextStyle(color: Sb.of(c).muted, fontSize: size, height: 1.5);

class _StoreScreenState extends State<StoreScreen> with SingleTickerProviderStateMixin {
  final key = GlobalKey<LoadViewState<_Data>>();
  late final tabs = TabController(length: 5, vsync: this, initialIndex: _tabIndex(widget.tab));
  String title = 'متجر';

  /// «السجل» and «التذاكر»: their page (10 a page) and the top each pager brings back into view
  int histPage = 1, tkPage = 1;
  final histKey = GlobalKey(), tkKey = GlobalKey();

  /// a page of [n] things, 10 a page: (the page kept inside them, how many pages, from, to)
  static (int, int, int, int) _slice(int page, int n) {
    final pages = n == 0 ? 1 : (n + 9) ~/ 10, p = page.clamp(1, pages);
    return (p, pages, (p - 1) * 10, p * 10 > n ? n : p * 10);
  }

  @override
  void didUpdateWidget(StoreScreen old) {
    super.didUpdateWidget(old);
    if (old.tab != widget.tab) tabs.animateTo(_tabIndex(widget.tab));
  }

  @override
  void dispose() {
    tabs.dispose();
    super.dispose();
  }

  Future<_Data> _load() async {
    final r = await Future.wait([Api.I.sa('store', q: {'id': '${widget.id}'}), _soft(Api.I.sa('stores')), _soft(Api.I.sa('plans'))]);
    final data = _Data(r[0], r[1].ls('stores'), r[1].ls('plans'), r[2].has('usdRate') ? r[2].n('usdRate') : 50);
    final n = data.s.s('name');
    if (mounted && n.isNotEmpty && n != title) setState(() => title = n);
    return data;
  }

  Future<void> reload() async => key.currentState?.reload();

  /// a server action from a confirm: the toast, then the store again
  Future<void> _run(Future<Object?> Function() call, String done) async {
    try {
      await call();
      if (!mounted) return;
      toast(context, done);
      await reload();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  /// the code in the WhatsApp message from the ads' page services.html (admin.html #sdCode, AdVisits.cs)
  Future<void> _adCode(Json s) async {
    final v = await prompt(context,
        title: 'كود زيارة الإعلان',
        body: 'الكود اللي في رسالة العميل على الواتساب لما جه من إعلان الخدمات. بيوصّل بيانات زيارته لميتا مع التجربة والاشتراك.',
        hint: 'SB-48213',
        required: true,
        maxLength: 20,
        ok: 'سجّله');
    if (v == null || v.isEmpty || !mounted) return;
    await _run(() => Api.I.sa('ad-visit', body: {'storeId': s.i('id'), 'code': v}), 'الكود اتسجّل على الحساب');
  }

  // ---------- the actions on top ----------
  Future<void> _loginAs(Json s) async {
    // the owner's cookie lands in the app's cookie jar; the web view takes the app's cookies
    await Api.I.sa('store-login', body: {'id': s.i('id')});
    if (!mounted) return;
    openWeb(context, 'dashboard.html', s.s('name'));
  }

  /// «📱 ابعتله من رقم Sellybot» (admin.html #waOne, 2026-11-30): one message now from Sellybot's own WhatsApp (MerchantReach.ToOne),
  /// his answer comes back to Sellybot's number. {المتجر} becomes the store's name.
  Future<void> _waOne(Json s) async {
    final p = s.s('phone');
    final local = RegExp(r'^20\d{10}$').hasMatch(p) ? '0${p.substring(2)}' : p;
    final t = await prompt(context,
        title: 'رسالة واتساب لـ «${s.s('name')}»',
        body: 'هتروح دلوقتي من رقم واتساب Sellybot لـ ${ltr(local)}، ورده هيوصل على رقم Sellybot. {المتجر} بتتكتب اسم متجره.',
        hint: 'أهلًا يا {المتجر} 👋 …',
        multiline: true,
        required: true,
        maxLength: 900,
        ok: 'ابعت');
    if (t == null || t.isEmpty || !mounted) return;
    try {
      await Api.I.sa('store-wa', body: {'id': s.i('id'), 'text': t});
      if (mounted) toast(context, 'الرسالة اتبعتت على الواتساب ✅');
    } catch (e) {
      if (mounted) toast(context, 'الرسالة ماتبعتتش: ${errText(e)}', error: true);
    }
  }

  /// «⏸️ إيقاف مؤقت» / «▶️ رجّعه يشتغل» (admin.html #pauseBtn, Pause.cs): the account, its other stores, the bot on every channel, the
  /// «متجري» site and every automatic message stop together; nothing is deleted. The owner lifts only a stop he made himself.
  Future<void> _pause(Json s) async {
    final on = s.s('status') == 'active';
    var why = '';
    if (on) {
      final t = await prompt(context,
          title: 'توقّف حساب «${s.s('name')}» مؤقتًا؟',
          body: 'البوت مش هيرد على زباينه على أي قناة، ومتجره على «متجري» هيتقفل، وكل الرسايل اللي بتتبعت لوحدها هتقف (عروض، تأكيد أوردرات، سلة متروكة، شحن، تقارير). مفيش حاجة بتتمسح، وأيام باقته ماشية. هو مايقدرش يرجّعه بنفسه، إنت بس.',
          hint: 'السبب (اختياري، بيظهر لك بس)',
          multiline: true,
          maxLength: 300,
          ok: 'وقّفه');
      if (t == null || !mounted) return;
      why = t;
    } else if (!await confirm(context, title: 'ترجّع حساب «${s.s('name')}»؟', body: 'البوت والمتجر والرسايل التلقائية هيرجعوا يشتغلوا على طول.', ok: 'رجّعه')) {
      return;
    }
    await _run(() => Api.I.sa('store-pause', body: {'id': s.i('id'), 'on': on, 'why': why}), on ? 'الحساب وقف مؤقتًا ⏸️' : 'الحساب رجع يشتغل ✅');
  }

  // «وقّف ردود البوت بس» (BotStop.cs): the answers only
  Future<void> _botStop(Json s) async {
    final on = s.m('botStop').isEmpty;
    if (on &&
        !await confirm(context,
            title: 'توقّف ردود بوت «${s.s('name')}»؟',
            body: 'البوت مش هيرد على زباينه على أي قناة لحد ما ترجّعه أو هو يرجّعه. رسايلهم بتوصله في «محادثاتي»، ومتجره وتأكيد الأوردرات شغالين.',
            ok: 'وقّف الردود')) {
      return;
    }
    await _run(() => Api.I.sa('store-bot', body: {'id': s.i('id'), 'on': on, 'min': 0}), on ? 'البوت وقف عن الرد' : 'البوت رجع يرد');
  }

  Future<void> _delete(Json s) async {
    final r = await showModalBottomSheet<Json>(context: context, isScrollControlled: true, useSafeArea: true, builder: (_) => _DeleteSheet(store: s));
    if (r == null || !mounted) return;
    final n = r.l('stores').length;
    toast(context, 'اتمسح «${s.s('name')}»${n > 1 ? ' ومعاه ${fmt(n - 1)}${n == 2 ? ' متجر تاني' : ' متاجر تانية'}' : ''} ✓');
    Badges.I.refresh();
    context.go('/stores');
  }

  /// «⏳ زوّد التجربة» (admin.html data-trialx, SuperAdmin.TrialExtend, 2026-12-12): more free-trial days at once; one that ended runs
  /// again from now. The owner hears it on WhatsApp from Sellybot's number while «ابعتله على الواتساب» is ticked.
  bool _trialTell = true;

  Future<void> _trialMore(Json s, int n) async {
    final d = n == 1 ? 'يوم' : n == 2 ? 'يومين' : '${fmt(n)} أيام';
    final tell = _trialTell;
    final ok = await confirm(context,
        title: 'تزوّد تجربة «${s.s('name')}» $d؟',
        body: tell ? 'وهيوصله رسالة على الواتساب من رقم Sellybot إن التجربة اتزوّدت ولحد إمتى.' : 'من غير رسالة على الواتساب.',
        ok: 'زوّد $d');
    if (!ok || !mounted) return;
    try {
      final r = await Api.I.sa('trial-extend', body: {'storeId': s.i('id'), 'days': n, 'tell': tell});
      if (!mounted) return;
      final msg = 'التجربة اتزوّدت $d، لحد ${date(r.s('ends'))}';
      if (tell && !r.b('told')) {
        toast(context, '$msg، بس رسالة الواتساب ماتبعتتش: ${r.s('waWhy')}', error: true);
      } else {
        toast(context, '$msg${r.b('told') ? ' ✓ واتبعتله على الواتساب' : ''}');
      }
      await reload();
    } catch (e) {
      if (mounted) toast(context, 'التجربة ماتزوّدتش: ${errText(e)}', error: true);
    }
  }

  /// «🛍️ متجري ببلاش» (admin.html data-shopfree, SuperAdmin.ShopFree, 2026-12-15): free days for «متجري» alone; 0 ends them now.
  bool _shopTell = true;

  Future<void> _shopFree(Json s, int n) async {
    final d = n == 1 ? 'يوم' : n == 2 ? 'يومين' : '${fmt(n)} أيام';
    final tell = n > 0 && _shopTell;
    final ok = n == 0
        ? await confirm(context,
            title: 'توقف «متجري» ببلاش؟',
            body: 'المتجر هيتقفل قدام الزباين من دلوقتي لحد ما التاجر يدفع الإيجار أو تزوّده أيام تاني. منتجاته وأوردراته محفوظة، والمساعد مابيتأثرش بتجربته.',
            ok: 'وقّفها',
            danger: true)
        : await confirm(context,
            title: 'تزوّد «متجري» عند «${s.s('name')}» $d؟',
            body: 'للمتجر بس: تجربة المساعد والواتساب مابيتغيروش. ${tell ? 'وهيوصله رسالة على الواتساب من رقم Sellybot.' : 'من غير رسالة على الواتساب.'}',
            ok: 'زوّد $d');
    if (!ok || !mounted) return;
    try {
      final r = await Api.I.sa('shop-free', body: {'storeId': s.i('id'), 'days': n, 'tell': tell});
      if (!mounted) return;
      final msg = n == 0 ? '«متجري» ببلاش وقف، والمتجر اتقفل على الزباين' : '«متجري» اتزوّد $d، لحد ${date(r.s('ends'))}';
      if (n > 0 && !r.b('open')) {
        toast(context, '$msg، بس المتجر لسه مقفول قدام الزباين (الحساب واقف، أو المتجر مقفول من الإدارة أو مستني مراجعة)', error: true);
      } else if (tell && !r.b('told')) {
        toast(context, '$msg، بس رسالة الواتساب ماتبعتتش: ${r.s('waWhy')}', error: true);
      } else {
        toast(context, '$msg${r.b('told') ? ' ✓ واتبعتله على الواتساب' : ''}');
      }
      await reload();
    } catch (e) {
      if (mounted) toast(context, '${n == 0 ? 'ماوقفتش' : 'الأيام ماتزوّدتش'}: ${errText(e)}', error: true);
    }
  }

  /// «متجري»'s free days, in words (admin.html shopFreeText)
  String _shopFreeText(Json f) {
    if (f.b('paid')) return 'مش محتاجها: «متجري» شغال باشتراك لحد ${date(f.s('until'))}';
    if (!f.b('used')) return 'لسه مابدأتش: ${f.i('days') == 2 ? 'يومين' : '${fmt(f.i('days'))} أيام'} من أول ما توافق على المتجر';
    final end = parseIso(f.s('free'));
    final h = end == null ? 0 : (end.difference(DateTime.now()).inMinutes / 60).ceil();
    return h > 0 ? 'شغالة لحد ${date(f.s('free'))} (فاضل ${h > 48 ? '${fmt((h / 24).ceil())} يوم' : '${fmt(h)} ساعة'})' : 'خلصت يوم ${date(f.s('free'))}، والمتجر مقفول';
  }

  Future<void> _nextCancel(Json s, Json next) async {
    final ok = await confirm(context,
        title: 'إلغاء النزول لباقة ${next.s('name')}؟',
        body: 'المتجر هيفضل على ${s.s('plan')} لحد ${date(s.s('planEndsAt'))} وبس. الدفعة المسجلة للباقة الجاية هتتشال من السجل، فلو العميل دفعها رجّعهاله أو سجّلها تاني.',
        ok: 'إلغاء التغيير',
        danger: true);
    if (!ok || !mounted) return;
    await _run(() => Api.I.sa('next-cancel', body: {'storeId': s.i('id')}), 'اتلغى التغيير');
  }

  Future<void> _cancelPlan(Json s) async {
    final ok = await confirm(context, title: 'إلغاء الباقة؟', body: 'المتجر هيرجع لحد التجربة المجانية من دلوقتي. السجل المالي هيفضل زي ما هو.', ok: 'إلغاء الباقة', danger: true);
    if (!ok || !mounted) return;
    await _run(() => Api.I.sa('subscription-cancel', body: {'storeId': s.i('id')}), 'اتلغت الباقة');
  }

  Future<void> _deleteSub(Json x) async {
    final ok = await confirm(context, title: 'مسح سجل الاشتراك؟', body: 'هيتشال من الإيرادات بس. مش بيغيّر باقة المتجر ولا تاريخ نهايتها.', ok: 'امسح السجل', danger: true);
    if (!ok || !mounted) return;
    await _run(() => Api.I.sa('subscription-delete', body: {'id': x.i('id')}), 'اتمسح السجل');
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: Text(title)),
      body: SafeArea(
        top: false,
        child: LoadView<_Data>(key: key, load: _load, refresh: false, builder: (context, x, _) => _page(context, x)),
      ),
    );
  }

  Widget _page(BuildContext context, _Data x) {
    final c = Sb.of(context);
    final d = x.d, s = x.s;
    final histN = d.l('subscriptions').length + s.l('requests').length;
    final bar = TabBar(
      controller: tabs,
      isScrollable: true,
      tabAlignment: TabAlignment.start,
      labelColor: c.brand,
      unselectedLabelColor: c.muted,
      indicatorColor: c.brand,
      dividerColor: Colors.transparent,
      labelStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w700, fontSize: 14.5),
      unselectedLabelStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w500, fontSize: 14.5),
      tabs: [
        const Tab(text: '💎 الاشتراك'),
        const Tab(text: '📊 الاستهلاك'),
        Tab(text: '🧾 السجل (${fmt(histN)})'),
        const Tab(text: '✏️ البيانات'),
        Tab(text: '🎧 التذاكر (${fmt(d.l('tickets').length)})'),
      ],
    );
    final barH = bar.preferredSize.height + 1;
    return NestedScrollView(
      headerSliverBuilder: (context, _) => [
        SliverToBoxAdapter(child: _header(context, x)),
        SliverOverlapAbsorber(
          handle: NestedScrollView.sliverOverlapAbsorberHandleFor(context),
          sliver: SliverPersistentHeader(pinned: true, delegate: _BarHeader(bar, barH, c.bg, c.line)),
        ),
      ],
      body: TabBarView(controller: tabs, children: [
        _Pane(name: 'plan', top: barH, onRefresh: reload, children: _planTab(context, x)),
        _Pane(name: 'usage', top: barH, onRefresh: reload, children: _usageTab(context, x)),
        _Pane(name: 'history', top: barH, onRefresh: reload, children: _historyTab(context, x)),
        _Pane(name: 'data', top: barH, onRefresh: reload, children: [
          _EditForm(key: ObjectKey(d), store: s, usdRate: x.usdRate, onSaved: reload, onDelete: () => _delete(s),
              extra: s.mOrNull('shopifyApp') == null ? null : _ShopAppBox(key: ObjectKey(s.m('shopifyApp')), store: s, onSaved: reload)),
        ]),
        _Pane(name: 'tickets', top: barH, onRefresh: reload, children: _ticketsTab(context, x)),
      ]),
    );
  }

  // ---------- the head: who the store is, its pills, the actions ----------
  Widget _header(BuildContext context, _Data x) {
    final c = Sb.of(context);
    final s = x.s;
    final grp = groupLine(s, x.stores);
    final phone = s.s('phone');
    return Padding(
      padding: const EdgeInsets.fromLTRB(16, 4, 16, 12),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Avatar(s.s('name'), size: 46),
          const SizedBox(width: 12),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(s.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 17.5)),
              Align(alignment: AlignmentDirectional.centerStart, child: Ltr('${s.s('slug')} · ${s.s('email')}', style: _muted(context))),
            ]),
          ),
        ]),
        if (grp != null) Padding(padding: const EdgeInsets.only(top: 8), child: Text(grp, style: _muted(context))),
        if (phone.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 4), child: Text('📱 واتساب صاحب المتجر: ${ltr('+$phone')}', style: _muted(context))),
        // when the account was made (the web's #sdMade)
        if (s.s('created').isNotEmpty)
          Padding(
            key: const ValueKey('store-made'),
            padding: const EdgeInsets.only(top: 4),
            child: Text('📅 اتعمل الحساب: ${date(s.s('created'))}، ${clock(s.s('created'))} (${ago(s.s('created'))})', style: _muted(context)),
          ),
        // «متجري» once published (the web's #sdShop, 2026-12-15); published but not opening now says so
        if (s.m('shopPage').s('url').isNotEmpty)
          InkWell(
            key: const ValueKey('store-shop-link'),
            onTap: () => openUrl(context, s.m('shopPage').s('url')),
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 6),
              child: Text.rich(TextSpan(style: _muted(context), children: [
                const TextSpan(text: '🛍️ لينك المتجر: '),
                TextSpan(text: ltr(s.m('shopPage').s('url').replaceFirst(RegExp('^https?://'), '')), style: TextStyle(color: c.brand, decoration: TextDecoration.underline)),
                if (!s.m('shopPage').b('open')) const TextSpan(text: ' · مقفول دلوقتي'),
              ])),
            ),
          ),
        const SizedBox(height: 10),
        Wrap(spacing: 6, runSpacing: 6, children: [
          planPill(context, s),
          statusPill(context, s),
          if (s.b('shopify')) Pill('🛍️ Shopify', color: c.info),
        ]),
        const SizedBox(height: 12),
        Wrap(spacing: 8, runSpacing: 8, children: [
          SmallAction('💬 افتح الشات ↗', onPressed: () => openUrl(context, '${Config.base}/index.html?store=${Uri.encodeComponent(s.s('slug'))}')),
          if (phone.isNotEmpty) SmallBusy('📱 ابعتله من رقم Sellybot', onPressed: () => _waOne(s)),
          if (phone.isNotEmpty) SmallAction('💬 كلّمه من موبايلك', onPressed: () => openWhatsApp(context, phone)),
          if (!s.b('isAdmin')) SmallBusy(s.s('status') == 'active' ? '⏸️ إيقاف مؤقت' : '▶️ رجّعه يشتغل', key: const ValueKey('store-pause'), onPressed: () => _pause(s)),
          if (!s.b('isAdmin') && s.s('status') == 'active' && s.containsKey('botStop')) SmallBusy(s.m('botStop').isEmpty ? 'وقّف ردود البوت بس' : 'خلّي البوت يرد', onPressed: () => _botStop(s)),
          SmallBusy('🔑 ادخل كصاحب المتجر', onPressed: () => _loginAs(s)),
          SmallAction('🗑️ حذف المتجر', danger: true, onPressed: () => _delete(s)),
        ]),
        if (s.s('status') != 'active' && s.m('paused').isNotEmpty)
          Padding(
            padding: const EdgeInsets.only(top: 12),
            child: Note(
                'الحساب واقف مؤقتًا ${s.m('paused').s('by') == 'owner' ? 'بطلب من صاحبه' : 'من الإدارة'}${s.m('paused').s('at').isEmpty ? '' : ' ${ago(s.m('paused').s('at'))}'}${s.m('paused').s('why').isEmpty ? '' : ' · السبب: ${s.m('paused').s('why')}'}. البوت مابيردش على أي قناة، ومتجره على «متجري» مقفول، وكل الرسايل التلقائية واقفة. مفيش حاجة اتمسحت، وأيام باقته ماشية.',
                color: c.warn,
                icon: '⏸️'),
          ),
      ]),
    );
  }

  // ---------- 💎 الاشتراك ----------
  List<Widget> _planTab(BuildContext context, _Data x) {
    final d = x.d, s = x.s;
    final dl = daysLeft(s.s('planEndsAt')) ?? 0;
    final next = s.mOrNull('next');
    final active = x.plans.where((p) => p.b('isActive')).toList();
    final now = DateTime.now();
    final waUntil = parseIso(s.s('waUntil'));
    final wa = s.b('waAlways')
        ? 'شغالة دايمًا (متجر الإدارة)'
        : waUntil == null
            ? 'مفيش (الواتساب نفسه جوه الباقة)'
            : waUntil.isAfter(now)
                ? 'لحد ${date(s.s('waUntil'))} (فاضل ${fmt(daysLeft(s.s('waUntil')))} يوم)'
                : 'خلصت يوم ${date(s.s('waUntil'))}';
    // a web sign-up that hasn't picked «المجانية» yet (FreeTrial.cs): its trial hasn't started
    final notStarted = s.has('trialStarted') && !s.b('trialStarted');
    String trial() {
      if (!s.b('trial')) return 'المتجر ده مالوش باقة. حده الحالي ${fmt(s.n('limitUsd'), 2)}\$ في الشهر.';
      final te = parseIso(s.s('trialEnds'));
      final over = te != null && !te.isAfter(now);
      return 'المتجر ده مالوش باقة، فهو على التجربة المجانية: ${fmt(s.i('msgLimit'))} رسالة مرة واحدة، '
          '${notStarted ? 'لسه مابدأهاش: بتبدأ لما يختار «المجانية» من «باقتي».' : over ? 'خلصت يوم ${date(s.s('trialEnds'))} والمساعد واقف لحد ما يشترك.' : s.b('trialWaits') ? 'شغالة، وأيامها لسه مابدأتش: بتبدأ مع أول ربط واتساب أو ماسنجر أو إنستجرام أو تيليجرام.' : 'لحد يوم ${date(s.s('trialEnds'))}.'} (استخدم الشهر ده ${fmt(s.i('messages'))})';
    }

    // «⏳ زوّد التجربة»: a trial that started, on a merchant's main store (a second store has no trial of its own)
    final canMore = s.b('trial') && !notStarted && s.i('parentId') == 0;
    final shopFree = s.mOrNull('shopFree');

    return [
      if (hasPlan(s))
        CalcBox([
          InfoRow('الباقة الحالية', value: s.s('plan'), bold: true),
          InfoRow(s.b('planExpired') ? 'خلصت يوم' : 'بتخلص يوم', value: '${date(s.s('planEndsAt'))}${s.b('planExpired') ? '' : ' (فاضل ${fmt(dl)} يوم)'}', bold: true),
          InfoRow('حد الاستهلاك الشهري', value: '${fmt(s.n('limitUsd'), 2)}\$ في Claude', bold: true),
          // a lower plan waiting for the current one to end: the admin can drop it
          if (next != null)
            InfoRow('الباقة الجاية',
                child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.end, children: [
                  Text('⬇️ ${next.s('name')} · من ${date(next.s('startsAt'))} لحد ${date(next.s('endsAt'))}',
                      textAlign: TextAlign.end, style: const TextStyle(fontSize: 14.5, fontWeight: FontWeight.w700)),
                  const SizedBox(height: 6),
                  SmallAction('إلغاء التغيير', onPressed: () => _nextCancel(s, next)),
                ])),
        ])
      else
        CalcBox([
          Padding(padding: const EdgeInsets.symmetric(vertical: 4), child: Text(trial(), style: const TextStyle(height: 1.6))),
          if (canMore) ...[
            const SizedBox(height: 6),
            Wrap(spacing: 6, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
              const Text('⏳ زوّد التجربة:', style: TextStyle(fontWeight: FontWeight.w600)),
              SmallBusy('+ يوم', key: const ValueKey('trial-1'), onPressed: () => _trialMore(s, 1)),
              SmallBusy('+ يومين', key: const ValueKey('trial-2'), onPressed: () => _trialMore(s, 2)),
              SmallBusy('+ أسبوع', key: const ValueKey('trial-7'), onPressed: () => _trialMore(s, 7)),
            ]),
            InkWell(
              onTap: () => setState(() => _trialTell = !_trialTell),
              child: Row(mainAxisSize: MainAxisSize.min, children: [
                Checkbox(value: _trialTell, onChanged: (v) => setState(() => _trialTell = v ?? true)),
                const Flexible(child: Text('ابعتله على الواتساب إن التجربة اتزوّدت')),
              ]),
            ),
          ],
        ]),
      // WhatsApp comes with the plan; the paid extra numbers renew on their own monthly date
      CalcBox([InfoRow('📱 أرقام واتساب زيادة', value: wa, bold: true)]),
      // what kind of business, and the ads' code (admin.html #sdBiz)
      if (!s.b('isAdmin'))
        CalcBox([
          InfoRow('نوع النشاط',
              child: DropdownButton<String>(
                key: const ValueKey('store-biz'),
                value: const {'clinic', 'beauty', 'services', 'restaurant', 'fashion', 'accessories', 'supplements'}.contains(s.s('biz')) ? s.s('biz') : '',
                underline: const SizedBox.shrink(),
                isDense: true,
                items: const [
                  DropdownMenuItem(value: '', child: Text('متجر')),
                  DropdownMenuItem(value: 'clinic', child: Text('عيادة')),
                  DropdownMenuItem(value: 'beauty', child: Text('سنتر تجميل')),
                  DropdownMenuItem(value: 'services', child: Text('خدمات')),
                  DropdownMenuItem(value: 'restaurant', child: Text('مطعم')),
                  DropdownMenuItem(value: 'fashion', child: Text('ملابس')),
                  DropdownMenuItem(value: 'accessories', child: Text('إكسسوارات')),
                  DropdownMenuItem(value: 'supplements', child: Text('مكملات')),
                ],
                onChanged: (v) => _run(() => Api.I.sa('ad-visit', body: {'storeId': s.i('id'), 'kind': v ?? ''}), 'اتحفظ نوع النشاط'),
              )),
          if (s.s('adVisit').isNotEmpty)
            InfoRow('كود زيارة الإعلان', value: ltr(s.s('adVisit')), bold: true)
          else
            InfoRow('كود زيارة الإعلان', child: SmallAction('اكتب الكود', onPressed: () => _adCode(s))),
        ]),
      // «متجري»'s own free days, apart from the assistant's trial above
      if (shopFree != null)
        CalcBox([
          InfoRow('🛍️ «متجري» ببلاش', value: _shopFreeText(shopFree), bold: true),
          if (shopFree.b('used') && !shopFree.b('paid')) ...[
            const SizedBox(height: 6),
            Wrap(spacing: 6, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
              const Text('زوّد أيام المتجر:', style: TextStyle(fontWeight: FontWeight.w600)),
              SmallBusy('+ يوم', key: const ValueKey('shopfree-1'), onPressed: () => _shopFree(s, 1)),
              SmallBusy('+ يومين', key: const ValueKey('shopfree-2'), onPressed: () => _shopFree(s, 2)),
              SmallBusy('+ أسبوع', key: const ValueKey('shopfree-7'), onPressed: () => _shopFree(s, 7)),
              if (shopFree.b('on')) SmallBusy('وقّفها', key: const ValueKey('shopfree-0'), onPressed: () => _shopFree(s, 0)),
            ]),
            InkWell(
              onTap: () => setState(() => _shopTell = !_shopTell),
              child: Row(mainAxisSize: MainAxisSize.min, children: [
                Checkbox(value: _shopTell, onChanged: (v) => setState(() => _shopTell = v ?? true)),
                const Flexible(child: Text('ابعتله على الواتساب إن أيام المتجر اتزوّدت')),
              ]),
            ),
          ],
        ]),
      if (active.isEmpty)
        const CardBox(child: EmptyState('اعمل باقة الأول من صفحة الباقات', icon: '💎'))
      else
        _SubscribeForm(key: ObjectKey(d), store: s, plans: active, changes: d.ls('changes'), onDone: reload, onCancel: () => _cancelPlan(s)),
    ];
  }

  // ---------- 📊 الاستهلاك ----------
  List<Widget> _usageTab(BuildContext context, _Data x) {
    final c = Sb.of(context);
    final s = x.s, p = usePct(s);
    final usage = x.d.ls('usage');
    final origins = s.s('origins');
    final plan = s.s('plan').isNotEmpty;
    final trial = x.d.mOrNull('trialUsage');
    return [
      KpiGrid([
        CardBox(
          padding: const EdgeInsets.all(12),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
            Text(s.b('pool') ? 'استهلاك الباقة من أولها' : plan ? 'استهلاك الباقة الشهر ده' : 'الاستهلاك الشهر ده', style: _muted(context, 12.5)),
            const SizedBox(height: 6),
            Text(pct(p), style: TextStyle(fontSize: 21, fontWeight: FontWeight.w700, color: p >= 85 ? c.err : c.ink)),
            const SizedBox(height: 8),
            UsageBar(p.toDouble()),
          ]),
        ),
        Kpi(label: s.b('pool') ? 'رسايل الباقة من أولها' : plan ? 'رسايل الباقة الشهر ده' : 'رسائل الشهر ده', value: fmt(s.i('messages')), sub: s.i('messages') > 0 ? '≈ ${fmt(s.n('used') / s.n('messages'))} وحدة للرسالة' : null),
        Kpi(label: 'تكلفة Claude', value: fmt(s.n('costEgp'), 2), sub: 'جنيه الشهر ده'),
      ]),
      CalcBox([
        InfoRow('حجم داتا المتجر', value: '${fmt(s.i('chars'))} حرف', bold: true),
        InfoRow('المواقع المسموحة', child: Ltr(origins.isEmpty ? '—' : origins, align: TextAlign.end, style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w600))),
      ]),
      // the free trial in one line, then every month split into the trial's part and the plan's (the merchant only sees his plan's)
      if (trial != null)
        Section(title: '🎁 التجربة المجانية', children: [
          CalcBox([
            InfoRow('من ${date(trial.s('from'))} ${trial.b('toPlan') ? 'لحد تفعيل الباقة' : 'لحد'} ${date(trial.s('to'))}',
                value: '${fmt(trial.i('messages'))} رسالة · ${fmt(trial.n('costEgp'), 2)} ج.م', bold: true),
          ]),
        ]),
      Section(
        title: 'آخر الشهور',
        children: usage.isEmpty
            ? [const CardBox(child: EmptyState('لسه مفيش استهلاك', icon: '📊'))]
            : [
                for (final u in usage)
                  CardBox(
                    child: Row(children: [
                      Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text(ymName(u.s('month')), style: const TextStyle(fontWeight: FontWeight.w600)),
                          if (u.i('trialMessages') > 0 && u.i('planMessages') > 0) ...[
                            Text('🎁 تجربة: ${fmt(u.i('trialMessages'))} رسالة · ${fmt(u.n('trialCostEgp'), 2)} ج.م', style: _muted(context)),
                            Text('💎 باقة${u.s('planFrom').isNotEmpty ? ' من ${date(u.s('planFrom'))}' : ''}: ${fmt(u.i('planMessages'))} رسالة · ${fmt(u.n('planCostEgp'), 2)} ج.م', style: _muted(context)),
                          ] else
                            Text('${u.i('trialMessages') > 0 ? '🎁 تجربة: ' : plan ? '💎 باقة: ' : ''}${fmt(u.i('messages'))} رسالة · ${fmt(u.n('used'))} وحدة', style: _muted(context)),
                        ]),
                      ),
                      Text('${fmt(u.n('costEgp'), 2)} ج.م', style: const TextStyle(fontWeight: FontWeight.w700)),
                    ]),
                  ),
              ],
      ),
    ];
  }

  // ---------- 🧾 السجل: every request the store sent and every payment, newest first, by month ----------
  List<Widget> _historyTab(BuildContext context, _Data x) {
    final c = Sb.of(context);
    final d = x.d, s = x.s;
    final reqs = s.ls('requests'), subs = d.ls('subscriptions');
    final items = <({String at, Json? req, Json? sub})>[
      for (final r in reqs) (at: r.s('at'), req: r, sub: null),
      for (final p in subs) (at: p.s('at').isNotEmpty ? p.s('at') : p.s('startsAt'), req: null, sub: p),
    ];
    if (items.isEmpty) return [const CardBox(child: EmptyState('لسه مفيش طلبات ولا اشتراكات', icon: '🧾'))];
    final epoch = DateTime.fromMillisecondsSinceEpoch(0);
    items.sort((a, b) => (parseIso(b.at) ?? epoch).compareTo(parseIso(a.at) ?? epoch));
    final paid = subs.fold<double>(0, (t, p) => t + p.n('paid'));
    int by(String st) => reqs.where((r) => r.s('status') == st).length;

    final lk = d.mOrNull('priceLock'), rf = d.mOrNull('referral');
    final by0 = rf?.mOrNull('by');
    final summary = <String>[
      if (lk != null)
        '🔒 السعر القديم في ${lk.s('plan')}: ${money(lk.n('price'))} · '
            '${lk.i('left') > 0 && (parseIso(lk.s('expiresAt'))?.isAfter(DateTime.now()) ?? false) ? 'فاضل ${fmt(lk.i('left'))} من ${fmt(lk.i('months'))} شهور · لحد ${date(lk.s('expiresAt'))}' : 'خلص'}',
      if (rf != null && rf.i('joined') > 0)
        '🎁 دعا ${fmt(rf.i('joined'))} · اشترك ${fmt(rf.i('paid'))} · ليه ${money(rf.i('available') * rf.n('egp'))} خصم${rf.i('used') > 0 ? ' · اتخصم ${fmt(rf.i('used'))}' : ''}',
      if (by0 != null) '🤝 اتدعى من ${by0.s('name')} ${ltr(by0.s('slug'))}${by0.s('paidAt').isNotEmpty ? ' · ادّاله خصمه' : ''}',
    ];

    // 10 a page; each page starts with its month
    final (hp, hPages, from, to) = _slice(histPage, items.length);
    final line = <Widget>[];
    var mon = '';
    for (var i = from; i < to; i++) {
      final it = items[i];
      final m = monthYear(it.at);
      if (m != mon) {
        line.add(Padding(padding: EdgeInsetsDirectional.only(top: i == from ? 0 : 10, bottom: 6), child: Text(m, style: TextStyle(color: c.muted, fontWeight: FontWeight.w700, fontSize: 13.5))));
        mon = m;
      }
      final last = i == to - 1;
      line.add(it.req != null ? _reqItem(context, it.req!, last) : _subItem(context, it.sub!, last));
    }

    return [
      Wrap(spacing: 6, runSpacing: 6, children: [
        Pill('📨 ${fmt(reqs.length)} طلب'),
        if (by('pending') > 0) Pill('⏳ ${fmt(by('pending'))} مستني', color: c.warn),
        Pill('✓ ${fmt(by('approved'))} اتوافق', color: c.ok),
        if (by('rejected') > 0) Pill('✕ ${fmt(by('rejected'))} اترفض', color: c.err),
        Pill('💳 ${fmt(subs.length)} دفعة · ${money(paid)}', color: c.brand),
      ]),
      if (summary.isNotEmpty)
        CalcBox([
          for (final t in summary) Padding(padding: const EdgeInsets.symmetric(vertical: 4), child: Text(t, style: const TextStyle(fontSize: 14, height: 1.55))),
        ]),
      Column(key: histKey, crossAxisAlignment: CrossAxisAlignment.stretch, children: line),
      if (hPages > 1)
        PageNav(
          page: hp,
          pages: hPages,
          total: items.length,
          say: (k) => '${fmt(k)} حركة',
          onGo: (k) {
            setState(() => histPage = k);
            pageTop(histKey);
          },
        ),
    ];
  }

  /// one point on the line: a coloured dot with the icon, the line down to the next one, the text
  Widget _point(BuildContext context, String ic, Color tc, bool last, Widget body) {
    final c = Sb.of(context);
    return IntrinsicHeight(
      child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SizedBox(
          width: 34,
          child: Column(children: [
            Container(
              width: 30,
              height: 30,
              alignment: Alignment.center,
              decoration: BoxDecoration(color: tc.withValues(alpha: .14), shape: BoxShape.circle, border: Border.all(color: tc.withValues(alpha: .55))),
              child: Text(ic, style: const TextStyle(fontSize: 14)),
            ),
            if (!last) Expanded(child: Container(width: 2, color: c.line)),
          ]),
        ),
        const SizedBox(width: 10),
        Expanded(child: Padding(padding: const EdgeInsets.only(bottom: 14, top: 2), child: body)),
      ]),
    );
  }

  Widget _reqItem(BuildContext context, Json r, bool last) {
    final t = reqType(r);
    final meta = '${date(r.s('at'))} · ${money(r.n('amount'))} · ${r.s('method')}'
        '${r.s('refNo').isNotEmpty ? ' · 🔖 ${ltr(r.s('refNo'))}' : ''}'
        '${r.i('msgs') > 0 ? ' · ${fmt(r.i('msgs'))} رسالة' : ''}'
        '${r.s('waPhone').isNotEmpty ? ' · 📱 ${ltr('+${r.s('waPhone')}')}' : ''}';
    return _point(
      context,
      t.ic,
      t.c,
      last,
      Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Wrap(spacing: 6, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
          Text('📨 طلب ${reqTitle(r)}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14.5)),
          requestPill(context, r.s('status')),
        ]),
        const SizedBox(height: 2),
        Text(meta, style: _muted(context)),
        if (r.s('adminNote').isNotEmpty) Text('${r.s('status') == 'rejected' ? 'سبب الرفض: ' : 'ملاحظة: '}${r.s('adminNote')}', style: _muted(context)),
        if (r.s('calc').isNotEmpty) Text('📊 ${r.s('calc')}', style: _muted(context)),
      ]),
    );
  }

  Widget _subItem(BuildContext context, Json x, bool last) {
    final c = Sb.of(context);
    return _point(
      context,
      subIcon(x),
      const Color(0xFF2E9D5B),
      last,
      Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('✓ اتسجّل: ${x.s('plan')}${x.s('kind') == 'topup' ? '' : ' · ${subLen(x)}'} · ${money(x.n('paid'))}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14.5)),
            Text('${date(x.s('startsAt'))} ← ${date(x.s('endsAt'))} · ${x.s('method').isEmpty ? '—' : x.s('method')}${x.s('notes').isNotEmpty ? ' · ${x.s('notes')}' : ''}', style: _muted(context)),
          ]),
        ),
        IconButton(
          tooltip: 'امسح السجل ده',
          visualDensity: VisualDensity.compact,
          icon: Icon(Icons.close_rounded, color: c.err, size: 20),
          onPressed: () => _deleteSub(x),
        ),
      ]),
    );
  }

  // ---------- 🎧 التذاكر ----------
  List<Widget> _ticketsTab(BuildContext context, _Data x) {
    final c = Sb.of(context);
    final list = x.d.ls('tickets');
    if (list.isEmpty) return [const CardBox(child: EmptyState('مفيش تذاكر', icon: '🎧'))];
    final (tp, tPages, from, to) = _slice(tkPage, list.length);
    return [
      for (final t in list.sublist(from, to))
        CardBox(
          key: t == list[from] ? tkKey : null,
          onTap: () async {
            await context.push('/tickets/${t.i('id')}');
            reload();
          },
          child: Row(children: [
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(t.s('subject'), style: const TextStyle(fontWeight: FontWeight.w600)),
                Text(ago(t.s('updated')), style: _muted(context, 12.5)),
              ]),
            ),
            const SizedBox(width: 8),
            ticketPill(context, t.s('status')),
            Icon(Icons.chevron_left_rounded, color: c.muted),
          ]),
        ),
      if (tPages > 1)
        PageNav(
          page: tp,
          pages: tPages,
          total: list.length,
          say: (k) => '${fmt(k)} تذكرة',
          onGo: (k) {
            setState(() => tkPage = k);
            pageTop(tkKey);
          },
        ),
    ];
  }
}

/// the tabs, pinned under the app bar while the head scrolls away
class _BarHeader extends SliverPersistentHeaderDelegate {
  final TabBar bar;
  final double h;
  final Color bg, line;
  _BarHeader(this.bar, this.h, this.bg, this.line);
  @override
  double get minExtent => h;
  @override
  double get maxExtent => h;
  @override
  Widget build(BuildContext context, double shrinkOffset, bool overlapsContent) => SizedBox.expand(
        child: DecoratedBox(
          decoration: BoxDecoration(color: bg, border: Border(bottom: BorderSide(color: line))),
          child: Align(alignment: AlignmentDirectional.bottomStart, child: bar),
        ),
      );
  @override
  bool shouldRebuild(_BarHeader old) => true;
}

/// one tab's page: pull to refresh, kept alive while the admin looks at the other tabs (a half-typed form stays)
class _Pane extends StatefulWidget {
  final String name;
  final double top;
  final Future<void> Function() onRefresh;
  final List<Widget> children;
  const _Pane({required this.name, required this.top, required this.onRefresh, required this.children});
  @override
  State<_Pane> createState() => _PaneState();
}

class _PaneState extends State<_Pane> with AutomaticKeepAliveClientMixin {
  @override
  bool get wantKeepAlive => true;

  @override
  Widget build(BuildContext context) {
    super.build(context);
    final kids = widget.children;
    return RefreshIndicator(
      onRefresh: widget.onRefresh,
      edgeOffset: widget.top,
      child: CustomScrollView(
        key: PageStorageKey(widget.name),
        physics: const AlwaysScrollableScrollPhysics(),
        slivers: [
          SliverOverlapInjector(handle: NestedScrollView.sliverOverlapAbsorberHandleFor(context)),
          SliverPadding(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 96),
            sliver: SliverToBoxAdapter(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                for (var i = 0; i < kids.length; i++) ...[if (i > 0) const SizedBox(height: 12), kids[i]],
              ]),
            ),
          ),
        ],
      ),
    );
  }
}

// ---------- «تجديد أو تغيير الباقة»: what the server says each plan would do (changes[]), with the numbers, like the web's suggest() ----------
class _SubscribeForm extends StatefulWidget {
  final Json store;
  final List<Json> plans, changes;
  final Future<void> Function() onDone;
  final VoidCallback onCancel;
  const _SubscribeForm({super.key, required this.store, required this.plans, required this.changes, required this.onDone, required this.onCancel});
  @override
  State<_SubscribeForm> createState() => _SubscribeFormState();
}

const _methods = ['كاش', 'InstaPay', 'أورانج كاش'];

class _SubscribeFormState extends State<_SubscribeForm> {
  late Json plan;
  int months = 1;
  String method = _methods.first;
  final paid = TextEditingController(), notes = TextEditingController();
  String hint = '';

  Json get s => widget.store;

  Json _ch(Json p) => widget.changes.firstWhere((c) => c.i('planId') == p.i('id'), orElse: () => <String, dynamic>{'kind': 'new'});

  @override
  void initState() {
    super.initState();
    plan = widget.plans.firstWhere((p) => p.i('id') == s.i('planId'), orElse: () => widget.plans.first);
    _suggest();
  }

  @override
  void dispose() {
    paid.dispose();
    notes.dispose();
    super.dispose();
  }

  String _label(Json p) {
    final k = _ch(p).s('kind');
    return '${k == 'upgrade' ? '⬆️ ' : k == 'downgrade' ? '⬇️ ' : ''}${p.s('name')} — ${money(p.n('finalPrice'))}';
  }

  // the amount filled in for the pick (the admin can change it)
  void _suggest() {
    final ch = _ch(plan);
    if (ch.s('kind') == 'upgrade') {
      paid.text = plainNum(ch.n('amount'));
      hint = 'فرق السعر عن الأيام الباقية (تقدر تغيّره)';
    } else {
      paid.text = '${(plan.n('finalPrice') * months).round()}';
      hint = plan.n('finalPrice') < plan.n('priceEgp') ? 'السعر بعد الخصم. الأصلي ${money(plan.n('priceEgp') * months)}' : 'سعر الباقة × المدة';
    }
  }

  List<Widget> _what(BuildContext context, Json ch) {
    final c = Sb.of(context);
    final kind = ch.s('kind');
    final rows = <Widget>[];
    if (kind == 'upgrade') {
      rows.add(InfoRow('⬆️ ترقية فورية', value: 'من دلوقتي، والنهاية تفضل ${date(s.s('planEndsAt'))}', bold: true));
      rows.add(InfoRow('الحساب',
          value: '(${fmt(ch.n('newPrice'))} − ${fmt(ch.n('curPrice'))}) × ${fmt(ch.i('days'))} يوم ÷ ${fmt(ch.i('newDuration'))} = ${money(ch.n('amount'))}', bold: true));
    } else {
      final start = parseIso(ch.s('startsAt')) ?? DateTime.now();
      final end = DateTime(start.year, start.month, start.day + plan.i('durationDays') * months, start.hour, start.minute, start.second);
      final si = start.toIso8601String(), ei = end.toIso8601String();
      if (kind == 'downgrade') {
        rows.add(InfoRow('⬇️ نزول لباقة أقل', value: 'تبدأ لوحدها ${date(si)} لحد ${date(ei)}', bold: true));
        rows.add(InfoRow('لحد كده', value: '${s.s('plan')} شغالة زي ما هي', bold: true));
      } else if (kind == 'renew') {
        rows.add(InfoRow('🔁 تجديد', value: 'المدة الجديدة من ${date(si)} لحد ${date(ei)}', bold: true));
      } else {
        rows.add(InfoRow('اشتراك جديد', value: 'من النهارده لحد ${date(ei)}', bold: true));
      }
    }
    if (ch.s('blocked').isNotEmpty) {
      rows.add(InfoRow('⚠️', child: Text(ch.s('blocked'), textAlign: TextAlign.end, style: TextStyle(color: c.err, fontWeight: FontWeight.w600, fontSize: 14))));
    }
    return rows;
  }

  Future<void> _submit() async {
    final r = await Api.I.sa('subscribe', body: {
      'storeId': s.i('id'),
      'planId': plan.i('id'),
      'months': months,
      'paidEgp': readNumber(paid.text),
      'method': method,
      'notes': notes.text,
    });
    if (!mounted) return;
    final k = r.s('kind');
    waToast(context, k == 'upgrade' ? 'اترقّت الباقة ✓ لحد ${date(r.s('endsAt'))}' : k == 'downgrade' ? 'اتسجل ✓ الباقة الجديدة هتبدأ ${date(r.s('startsAt'))}' : 'اتسجل الاشتراك ✓ لحد ${date(r.s('endsAt'))}',
        r.s('waWhy'));
    widget.onDone();
  }

  Widget _choices<T>(List<T> values, T selected, String Function(T) label, ValueChanged<T> pick) => Wrap(spacing: 8, runSpacing: 8, children: [
        for (final v in values)
          ChoiceChip(
            label: Text(label(v), style: TextStyle(fontWeight: v == selected ? FontWeight.w700 : FontWeight.w500, color: v == selected ? Sb.of(context).brand : Sb.of(context).ink)),
            selected: v == selected,
            showCheckmark: false,
            onSelected: (_) => pick(v),
          ),
      ]);

  @override
  Widget build(BuildContext context) {
    final ch = _ch(plan);
    final kind = ch.s('kind'), up = kind == 'upgrade', blocked = ch.s('blocked').isNotEmpty;
    final label = up ? '⬆️ رقّي دلوقتي' : kind == 'downgrade' ? '⬇️ سجّل النزول' : '✓ تسجيل الاشتراك';
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(hasPlan(s) ? 'تجديد أو تغيير الباقة (أعلى أو أقل)' : 'تسجيل اشتراك', style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
        const SizedBox(height: 12),
        InkWell(
          borderRadius: BorderRadius.circular(12),
          onTap: () async {
            final p = await pickFrom<Json>(context, title: 'الباقة', items: widget.plans, label: _label, selected: plan);
            if (p != null && mounted) {
              setState(() {
                plan = p;
                _suggest();
              });
            }
          },
          child: InputDecorator(
            decoration: const InputDecoration(labelText: 'الباقة', suffixIcon: Icon(Icons.expand_more_rounded)),
            child: Text(_label(plan), style: const TextStyle(fontWeight: FontWeight.w600)),
          ),
        ),
        // an upgrade keeps the end date, so it has no length
        if (!up) ...[
          const SizedBox(height: 12),
          Text('المدة', style: _muted(context)),
          const SizedBox(height: 6),
          // the plan's own length times n («شهرين» for a 60-day plan, never «شهر»)
          _choices<int>(const [1, 2, 3, 6, 12], months, (n) {
            final d = plan.i('durationDays');
            if (d <= 0 || d == 30) return n == 1 ? 'شهر' : '${fmt(n)} شهور';
            return n == 1 ? planDur(d) : '${fmt(n)} × ${planDur(d)}';
          }, (n) => setState(() {
                months = n;
                _suggest();
              })),
        ],
        const SizedBox(height: 12),
        CalcBox(_what(context, ch)),
        const SizedBox(height: 14),
        Field(paid, 'المبلغ المدفوع (ج.م)', keyboard: TextInputType.number, helper: hint, dir: TextDirection.ltr),
        const SizedBox(height: 12),
        Text('طريقة الدفع', style: _muted(context)),
        const SizedBox(height: 6),
        _choices<String>(_methods, method, (m) => m, (m) => setState(() => method = m)),
        const SizedBox(height: 12),
        Field(notes, 'ملاحظات (اختياري)', hint: 'مثلًا: رقم التحويل', maxLength: 500),
        const SizedBox(height: 8),
        blocked
            ? SizedBox(width: double.infinity, child: FilledButton(onPressed: null, child: Text(label)))
            : BusyButton(label, expand: true, onPressed: _submit),
        if (hasPlan(s)) ...[
          const SizedBox(height: 10),
          Align(alignment: AlignmentDirectional.centerEnd, child: SmallAction('إلغاء الباقة', danger: true, onPressed: widget.onCancel)),
        ],
      ]),
    );
  }
}

// ---------- ✏️ البيانات: store-update and store-password, and the way to «حذف المتجر» ----------
class _EditForm extends StatefulWidget {
  final Json store;
  final double usdRate;
  final Future<void> Function() onSaved;
  final VoidCallback onDelete;
  final Widget? extra;   // «🛍️ أبلكيشن شوبي فاي من حسابنا» (_ShopAppBox), between the data and the password
  const _EditForm({super.key, required this.store, required this.usdRate, required this.onSaved, required this.onDelete, this.extra});
  @override
  State<_EditForm> createState() => _EditFormState();
}

class _EditFormState extends State<_EditForm> {
  Json get s => widget.store;
  late final name = TextEditingController(text: s.s('name'));
  late final email = TextEditingController(text: s.s('email'));
  late final limit = TextEditingController(text: plainNum(s.n('limitUsd')));
  final pass = TextEditingController();
  late String ends = s.s('planEndsAt').length >= 10 ? s.s('planEndsAt').substring(0, 10) : '';
  late bool active = s.s('status') == 'active';

  @override
  void dispose() {
    for (final c in [name, email, limit, pass]) {
      c.dispose();
    }
    super.dispose();
  }

  // the web's limHint: 1$ = 10,000,000 units, and the most it can cost at the dollar rate
  String get limHint {
    final v = readNumber(limit.text) ?? 0;
    return '≈ ${fmt(v * 10000000)} وحدة · تكلفة بالكتير ${money(v * widget.usdRate)}';
  }

  Future<void> _pickEnd() async {
    final cur = DateTime.tryParse(ends) ?? DateTime.now();
    final d = await showDatePicker(context: context, initialDate: cur, firstDate: DateTime(2020), lastDate: DateTime(2100));
    if (d == null || !mounted) return;
    String two(int n) => n.toString().padLeft(2, '0');
    setState(() => ends = '${d.year}-${two(d.month)}-${two(d.day)}');
  }

  Future<void> _save() async {
    final body = <String, dynamic>{
      'id': s.i('id'),
      'name': name.text,
      'email': email.text.trim(),
      'limitUsd': readNumber(limit.text) ?? limit.text.trim(),
      'status': active ? 'active' : 'suspended',
    };
    if (hasPlan(s) && ends.isNotEmpty) body['planEndsAt'] = ends;
    await Api.I.sa('store-update', body: body);
    if (!mounted) return;
    toast(context, 'اتحفظت بيانات المتجر');
    widget.onSaved();
  }

  Future<void> _password() async {
    await Api.I.sa('store-password', body: {'id': s.i('id'), 'password': pass.text});
    pass.clear();
    if (mounted) toast(context, 'اتغير الباسورد ✓ ابعته لصاحب المتجر.');
  }

  @override
  Widget build(BuildContext context) {
    final c = Sb.of(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Field(name, 'اسم المتجر', maxLength: 100),
          const SizedBox(height: 4),
          Field(email, 'إيميل صاحب المتجر', keyboard: TextInputType.emailAddress, dir: TextDirection.ltr),
          const SizedBox(height: 14),
          Field(limit, 'حد الاستهلاك الشهري (دولار في Claude)',
              keyboard: const TextInputType.numberWithOptions(decimal: true), dir: TextDirection.ltr, helper: limHint, onChanged: (_) => setState(() {})),
          if (hasPlan(s)) ...[
            const SizedBox(height: 14),
            InkWell(
              borderRadius: BorderRadius.circular(12),
              onTap: _pickEnd,
              child: InputDecorator(
                decoration: const InputDecoration(labelText: 'نهاية الاشتراك', suffixIcon: Icon(Icons.calendar_month_rounded)),
                child: Text(ends.isEmpty ? '—' : date(ends), style: const TextStyle(fontWeight: FontWeight.w600)),
              ),
            ),
          ],
          const SizedBox(height: 6),
          SwitchRow(title: 'المتجر شغال', sub: 'لو اتقفل، الشات بيختفي من موقعه', value: active, onChanged: (v) => setState(() => active = v)),
          const SizedBox(height: 8),
          BusyButton('حفظ', expand: true, onPressed: _save),
        ]),
      ),
      if (widget.extra != null) ...[const SizedBox(height: 12), widget.extra!],
      const SizedBox(height: 12),
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const Text('باسورد جديد لصاحب المتجر', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
          const SizedBox(height: 12),
          Field(pass, 'الباسورد الجديد', hint: '8 حروف على الأقل', keyboard: TextInputType.visiblePassword, dir: TextDirection.ltr),
          const SizedBox(height: 10),
          Align(alignment: AlignmentDirectional.centerStart, child: BusyButton('تغيير', ghost: true, onPressed: _password)),
        ]),
      ),
      const SizedBox(height: 12),
      CardBox(
        color: c.err.withValues(alpha: .05),
        border: c.err.withValues(alpha: .35),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text('حذف المتجر نهائيًا', style: TextStyle(fontSize: 15.5, fontWeight: FontWeight.w700, color: c.err)),
          const SizedBox(height: 4),
          Text('المتجر وكل داتاته، ومتجره المؤجر بصوره ودومينه، وربط الواتساب والماسنجر والتليجرام. هتشوف كل اللي هيتمسح قبل ما تأكد.', style: _muted(context, 13.5)),
          const SizedBox(height: 10),
          Align(alignment: AlignmentDirectional.centerStart, child: SmallAction('🗑️ حذف المتجر…', danger: true, onPressed: widget.onDelete)),
        ]),
      ),
    ]);
  }
}

// ---------- «🛍️ أبلكيشن شوبي فاي من حسابنا» (admin.html shopAppBox, ShopifyApp.cs, 2026-12-12): an app named Sellybot made for this store in
// Sellybot's Dev Dashboard (custom distribution). Its URLs and scopes to type there; its domain, Client ID, secret (never shown back) and
// install link here (shopify-app-save); shopify-app-clear while it isn't the live link ----------
const _shAppState = {'requested': '🙋 التاجر طالبه', 'waiting': '⏳ مستني التاجر يسطّب', 'linked': '✅ متربط', 'expired': '⚠️ الربط وقف: التاجر يفتحه تاني من Shopify', 'removed': '✕ اتشال من Shopify'};

class _ShopAppBox extends StatefulWidget {
  final Json store;
  final Future<void> Function() onSaved;
  const _ShopAppBox({super.key, required this.store, required this.onSaved});
  @override
  State<_ShopAppBox> createState() => _ShopAppBoxState();
}

class _ShopAppBoxState extends State<_ShopAppBox> {
  Json get a => widget.store.m('shopifyApp');
  late final shop = TextEditingController(text: a.s('shop'));
  late final client = TextEditingController(text: a.s('clientId'));
  late final link = TextEditingController(text: a.s('link'));
  final secret = TextEditingController();

  @override
  void dispose() {
    for (final c in [shop, client, link, secret]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _save() async {
    final r = await Api.I.sa('shopify-app-save', body: {
      'id': widget.store.i('id'),
      'shop': shop.text.trim(),
      'clientId': client.text.trim(),
      'secret': secret.text.trim(),
      'link': link.text.trim(),
    });
    if (!mounted) return;
    // a new install link goes to the owner on WhatsApp by itself (ShopifyApp.Tell): say if it did, or why not
    toast(context, r.b('sent') ? 'اتحفظ ✓ ولينك التسطيب اتبعت للتاجر على الواتساب' : r.s('wa').isNotEmpty ? 'اتحفظ ✓ بس اللينك مااتبعتش على الواتساب: ${r.s('wa')}' : 'اتحفظ أبلكيشن شوبي فاي ✓');
    widget.onSaved();
  }

  Future<void> _clear() async {
    final ok = await confirm(context,
        title: 'تمسح أبلكيشن شوبي فاي بتاع «${widget.store.s('name')}»؟',
        body: 'بياناته هتتمسح من هنا، ولينك التسطيب اللي مع التاجر مش هيربط تاني. الأبلكيشن نفسه امسحه من Dev Dashboard.',
        ok: 'امسحه',
        danger: true);
    if (!ok || !mounted) return;
    try {
      await Api.I.sa('shopify-app-clear', body: {'id': widget.store.i('id')});
      if (!mounted) return;
      toast(context, 'اتمسح ✓');
      widget.onSaved();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Widget _copyRow(String label, String v) => InfoRow(label,
      child: InkWell(
        onTap: () => copyText(context, v),
        child: Text('${ltr(v)}  نسخ', textAlign: TextAlign.end, style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w600)),
      ));

  @override
  Widget build(BuildContext context) {
    final c = Sb.of(context);
    final st = a.s('state');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          const Expanded(child: Text('🛍️ أبلكيشن شوبي فاي من حسابنا', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700))),
          Pill(_shAppState[st] ?? 'مش متجهز', color: st == 'linked' ? c.ok : st == 'expired' || st == 'removed' ? c.err : c.muted),
        ]),
        const SizedBox(height: 6),
        if (st == 'requested') ...[
          Note('التاجر طلب الأبلكيشن لمتجره ${ltr(a.s('shop'))}. قول لـ Claude: «جهّز شوبي فاي لـ ${widget.store.s('slug')}»، أو اعمله بإيدك وحط بياناته تحت.', color: c.info),
          const SizedBox(height: 6),
        ],
        Text('اعمل أبلكيشن اسمه Sellybot للمتجر ده في Dev Dashboard بتاعنا (Custom distribution)، وحط في الـ Version الأرقام دي، وبعدين حط بياناته هنا. لينك التسطيب الجديد بيتبعت للتاجر على الواتساب لوحده.',
            style: _muted(context, 13)),
        const SizedBox(height: 6),
        _copyRow('App URL', a.s('appUrl')),
        _copyRow('Redirect URL', a.s('redirectUrl')),
        _copyRow('Scopes', a.s('scopes')),
        const SizedBox(height: 8),
        Field(shop, 'دومين متجره على Shopify', hint: 'my-shop.myshopify.com', keyboard: TextInputType.url, dir: TextDirection.ltr),
        const SizedBox(height: 4),
        Field(client, 'Client ID', dir: TextDirection.ltr),
        const SizedBox(height: 4),
        Field(secret, 'Client secret', hint: a.b('hasSecret') ? 'متحفظ، سيبه فاضي لو مش هتغيّره' : null, obscure: true, dir: TextDirection.ltr),
        const SizedBox(height: 4),
        Field(link, 'لينك التسطيب (Generate link)', hint: 'https://admin.shopify.com/...', keyboard: TextInputType.url, dir: TextDirection.ltr),
        const SizedBox(height: 10),
        BusyButton('حفظ', expand: true, onPressed: _save),
        if (a.s('link').isNotEmpty || (st.isNotEmpty && st != 'linked')) ...[
          const SizedBox(height: 8),
          Wrap(spacing: 8, runSpacing: 8, children: [
            if (a.s('link').isNotEmpty) SmallAction('📋 انسخ لينك التسطيب', onPressed: () => copyText(context, a.s('link'))),
            if (st.isNotEmpty && st != 'linked') SmallAction('امسح الأبلكيشن', danger: true, onPressed: _clear),
          ]),
        ],
      ]),
    );
  }
}

// ---------- «🗑️ حذف المتجر»: everything that goes with it (StoreWipe.cs Info), then the store's slug typed to confirm ----------
const _shopState = {'draft': 'لسه بيتجهز', 'review': 'مستني المراجعة', 'live': 'شغال', 'closed': 'مقفول'};

class _DeleteSheet extends StatefulWidget {
  final Json store;
  const _DeleteSheet({required this.store});
  @override
  State<_DeleteSheet> createState() => _DeleteSheetState();
}

class _DeleteSheetState extends State<_DeleteSheet> {
  Json? w;
  String? loadError, error;
  final typed = TextEditingController();
  bool busy = false;

  Json get s => widget.store;
  bool get match => typed.text.trim().toLowerCase() == s.s('slug').toLowerCase();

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
      final r = await Api.I.sa('store-wipe', body: {'id': s.i('id')});
      if (mounted) setState(() => w = r);
    } catch (e) {
      if (mounted) setState(() => loadError = errText(e));
    }
  }

  Future<void> _go() async {
    setState(() {
      busy = true;
      error = null;
    });
    try {
      final r = await Api.I.sa('store-delete', body: {'id': s.i('id'), 'confirm': typed.text.trim().toLowerCase()});
      if (mounted) Navigator.pop(context, r);
    } catch (e) {
      if (mounted) {
        setState(() {
          busy = false;
          error = errText(e);
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
      child: ConstrainedBox(
        constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(context).height * .88),
        child: SingleChildScrollView(
          padding: const EdgeInsets.fromLTRB(20, 0, 20, 20),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
            Text('🗑️ حذف «${s.s('name')}» نهائيًا', style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
            Align(alignment: AlignmentDirectional.centerStart, child: Ltr('${s.s('slug')} · ${s.s('email')}', style: _muted(context))),
            const SizedBox(height: 14),
            ..._body(context),
          ]),
        ),
      ),
    );
  }

  List<Widget> _body(BuildContext context) {
    final c = Sb.of(context);
    if (loadError != null) return [Note(loadError!, color: c.err, icon: '⚠️')];
    final w = this.w;
    if (w == null) return const [Center(child: Padding(padding: EdgeInsets.all(24), child: CircularProgressIndicator()))];
    // Sellybot's own store: only the reason
    if (w.s('refuse').isNotEmpty) {
      return [
        Text(w.s('refuse'), style: _muted(context, 14.5)),
        const SizedBox(height: 14),
        Align(alignment: AlignmentDirectional.centerStart, child: OutlinedButton(onPressed: () => Navigator.pop(context), child: const Text('تمام'))),
      ];
    }
    String n(int v, String one, String many) => v > 0 ? '${fmt(v)} ${v == 1 ? one : many}' : '';
    Widget? row(String label, String v) => v.isEmpty ? null : InfoRow(label, value: v, bold: true);
    final things = [n(w.i('products'), 'منتج', 'منتج'), n(w.i('orders'), 'أوردر', 'أوردر'), n(w.i('customers'), 'عميل', 'عميل'), n(w.i('images'), 'صورة', 'صورة')]
        .where((t) => t.isNotEmpty)
        .join(' · ');
    final links = [
      if (w.i('wa') > 0) '📱 واتساب (${fmt(w.i('wa'))})',
      if (w.i('meta') > 0) '💬 ماسنجر / إنستجرام (${fmt(w.i('meta'))})',
      if (w.i('tg') > 0) '✈️ تليجرام',
    ].join(' · ');
    final shops = w.ls('shops'), linked = w.ls('linked');
    return [
      const Text('هيتمسح كل ده ومش هينفع يرجع:', style: TextStyle(fontWeight: FontWeight.w600)),
      const SizedBox(height: 10),
      for (final sh in shops) ...[
        CalcBox([
          InfoRow('🏪 متجره المؤجر',
              child: Wrap(alignment: WrapAlignment.end, spacing: 6, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                Text(sh.s('name'), style: const TextStyle(fontWeight: FontWeight.w700)),
                Pill(_shopState[sh.s('status')] ?? sh.s('status')),
              ])),
          InfoRow('العنوان',
              child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.end, children: [
                InkWell(
                  onTap: () => openUrl(context, sh.s('url')),
                  child: Ltr('${sh.s('url').replaceFirst(RegExp(r'^https?://'), '')} ↗', align: TextAlign.end, style: TextStyle(color: c.brand, fontWeight: FontWeight.w600)),
                ),
                if (sh.s('domain').isNotEmpty) Ltr(sh.s('domain'), align: TextAlign.end, style: const TextStyle(fontWeight: FontWeight.w600)),
              ])),
          if (shops.length > 1) InfoRow('تبع', value: sh.s('store'), bold: true),
        ]),
        const SizedBox(height: 10),
      ],
      CalcBox([
        ?row('📦 المتجر المؤجر', things),
        ?row('🧠 داتا المساعد', n(w.i('knowledge'), 'حاجة', 'حاجة')),
        ?row('💬 المحادثات', n(w.i('chats'), 'محادثة', 'محادثة')),
        ?row('💎 الاشتراكات', w.i('subscriptions') > 0 ? '${n(w.i('subscriptions'), 'اشتراك', 'اشتراك')}${w.n('paidEgp') > 0 ? ' · ${money(w.n('paidEgp'))} هتتشال من حساب الإيرادات' : ''}' : ''),
        ?row('🎧 التذاكر', n(w.i('tickets'), 'تذكرة', 'تذكرة')),
        ?row('🔗 الربط اللي هيتفك', links),
        const InfoRow('⚙️ الحساب', value: 'الإيميل والباسورد والاستهلاك والإعدادات', bold: true),
      ]),
      if (linked.isNotEmpty) ...[
        const SizedBox(height: 10),
        Note('متاجره التانية هتتمسح معاه: ${linked.map((x) => '${x.s('name')} (${ltr(x.s('slug'))})').join('، ')}. بتتفتح من حساب المتجر ده بس، فمش هيبقى ليها صاحب.',
            color: c.warn, icon: '🔗'),
      ],
      if (shops.isNotEmpty) ...[
        const SizedBox(height: 10),
        Text('الصور والملفات بتتمسح من السيرفر على طول، ونسخ الصفحات المتخزنة بتتشال، والدومين الخاص بيتشال من Cloudflare خلال دقايق.', style: _muted(context)),
      ],
      const SizedBox(height: 16),
      Text.rich(TextSpan(children: [
        const TextSpan(text: 'اكتب المعرّف '),
        TextSpan(text: ltr(s.s('slug')), style: const TextStyle(fontWeight: FontWeight.w700)),
        const TextSpan(text: ' عشان تأكد'),
      ])),
      const SizedBox(height: 8),
      TextField(
        controller: typed,
        textDirection: TextDirection.ltr,
        autocorrect: false,
        enableSuggestions: false,
        keyboardType: TextInputType.visiblePassword,
        decoration: InputDecoration(hintText: s.s('slug')),
        onChanged: (_) => setState(() {}),
        onSubmitted: (_) {
          if (match && !busy) _go();
        },
      ),
      if (error != null) ...[const SizedBox(height: 10), Note(error!, color: c.err, icon: '⚠️')],
      const SizedBox(height: 14),
      Row(children: [
        Expanded(
          child: FilledButton(
            style: FilledButton.styleFrom(backgroundColor: c.err),
            onPressed: match && !busy ? _go : null,
            child: busy ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : const Text('🗑️ امسح نهائيًا'),
          ),
        ),
        const SizedBox(width: 10),
        TextButton(onPressed: busy ? null : () => Navigator.pop(context), child: Text('إلغاء', style: TextStyle(color: c.muted))),
      ]),
    ];
  }
}
