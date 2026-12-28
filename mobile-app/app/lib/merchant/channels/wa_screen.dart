// /m/wa «واتساب» (api/whatsapp.ashx, WhatsAppHandler in WhatsApp.cs), the web's data-panel="wa" card «ربط واتساب المتجر» (renderWa):
//   - not connected: the WhatsApp service card when it's what stands in the way (upsell; «💎 اشترك في باقة» opens the plans in «باقتي»,
//     or the plan's renewal when the plan has WhatsApp inside), the plan that brings it (me.waComing), the platform's notice, or
//     «📱 اربط واتساب المتجر» (link)
//   - connected but no phone: WaLinkBox (a code on the same phone, or the QR every 4 s from another one); after the phone removed the
//     link, «📷 اربطه تاني» first
//   - linked: the state, «المساعد بيرد على الواتساب» (enable), the numbers, «ابعت رسالة تجربة» (test {phone}), «📱 اربط موبايل تاني»
//     (unlink), «إلغاء الربط» (disconnect, red)
//   - in tabs, like the web's #waTabs (the user, 2026-12-28): «الربط» (this card) · «الأرقام والفريق» (MWaLinesScreen) ·
//     «رسايل البيع» and «تقارير وتنبيهات» (MGrowthScreen, each when the plan has its features) · «معلومات»; /m/wa?tab=link|lines|sell|alerts|info
//     (the old /m/wa-lines and /m/growth open their tab)
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../core/sales.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart';
import 'growth_screen.dart';
import 'quiet_time.dart';
import 'wa_lines_screen.dart';
import 'wa_link.dart';

const waLive = {'WORKING': 'متصل', 'CONNECTED': 'متصل', 'ACTIVE': 'متصل', 'SCAN_QR_CODE': 'مستني مسح الـ QR', 'STARTING': 'بيبدأ…', 'STOPPED': 'متوقف', 'FAILED': 'فيه مشكلة'};

class MWaScreen extends StatefulWidget {
  final String tab;   // ?tab= (the web's #wa/<tab>)
  const MWaScreen({super.key, this.tab = ''});
  @override
  State<MWaScreen> createState() => _MWaScreenState();
}

class _MWaScreenState extends State<MWaScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final testPhone = TextEditingController();
  Json? fresh;
  String msg = '';
  bool msgOk = false, qrOpen = false;

  @override
  void dispose() {
    testPhone.dispose();
    super.dispose();
  }

  Future<Json> _load() async {
    final d = asJson(await Api.I.get('whatsapp.ashx'));
    fresh = null;
    return d;
  }

  Future<void> _reload() async => key.currentState?.reload();

  Future<Json> _post(String action, [Json? body]) async => asJson(await Api.I.post('whatsapp.ashx', body ?? {}, q: {'action': action}));

  void _say(String t, [bool ok = false]) => setState(() {
        msg = t;
        msgOk = ok;
      });

  // the two feature tabs, each with what the plan has (the web's data-feat on the tab)
  bool get _sell => ['carts', 'restock'].any(Me.I.can);
  bool get _alerts => ['report', 'handoff'].any(Me.I.can);

  @override
  Widget build(BuildContext context) {
    final sell = _sell, alerts = _alerts;
    return PfPage(
      title: 'واتساب',
      tab: widget.tab,
      actions: [IconButton(tooltip: '🔄 حدّث الحالة', icon: const Icon(Icons.refresh_rounded), onPressed: _reload)],
      onRefresh: _reload,
      tabs: [
        ('link', 'الربط', (_) => const <Widget>[]),
        ('lines', 'الأرقام والفريق', (_) => const <Widget>[]),
        if (sell) ('sell', 'رسايل البيع', (_) => const <Widget>[]),
        if (alerts) ('alerts', 'تقارير وتنبيهات', (_) => const <Widget>[]),
        ('info', 'معلومات', (_) => const <Widget>[]),
      ],
      // each tab loads its own part (whatsapp.ashx · wa-lines.ashx · growth.ashx) and stays as it was while another one is open
      views: TabBarView(children: [
        PfKeep(child: LoadView<Json>(key: key, load: _load, builder: (context, d, reload) => _page(context, fresh ?? d))),
        const PfKeep(child: MWaLinesScreen()),
        if (sell) const PfKeep(child: MGrowthScreen(part: 'sell')),
        if (alerts) const PfKeep(child: MGrowthScreen(part: 'alerts')),
        pfPane('info', _reload, _info),
      ]),
    );
  }

  /// «معلومات»: how it works, and the pictures + voice notes it understands (the web's #waWhy and #gfImages)
  List<Widget> _info(BuildContext context) {
    final s = Sb.of(context);
    return [
      Panel(title: 'إزاي بيشتغل؟', children: [
        Steps([
          const ('نفس ردود الموقع', 'نفس الداتا والتعليمات، بس على رقم الواتساب بتاعك وبشكل رسايل الواتساب.'),
          const ('فاكر المحادثة', 'بيفتكر كلام الزبون في آخر 24 ساعة، ولو بعت كذا رسالة ورا بعض بيرد عليهم مرة واحدة.'),
          ('لو رديت بنفسك بيسكت', 'لما ترد على زبون من موبايلك، المساعد يسيبلك المحادثة دي ${quietWords(quietNow())}. غيّر المدة من «المساعد».'),
          const ('من نفس رصيدك', 'كل رد على الواتساب بيتحسب رسالة من رصيد باقتك، زي الموقع بالظبط. الجروبات مش بيرد فيها.'),
        ]),
      ]),
      if (Me.I.can('waimages'))
        Panel(
          title: '📷 المساعد بيفهم الصور',
          sub: 'الزبون يبعت صورة منتج شافه في حتة تانية، والمساعد يدوّر في منتجاتك ويرشّحله الأقرب بسعره ولينكه. ولو صورة مشكلة، يعتذر ويقوله إنك هتتابع معاه.',
          children: [Text('🎤 والفويس نوت كمان: المساعد بيسمعها ويرد عليها زي الرسالة المكتوبة.', style: TextStyle(color: s.muted, fontSize: 13))],
        ),
    ];
  }

  Widget _page(BuildContext context, Json wa) {
    final on = wa.b('connected');
    return Items([
      Text('نفس المساعد، بنفس داتا متجرك وطريقة كلامه، يرد على زباينك على رقم واتساب المتجر 24 ساعة.', style: TextStyle(color: Sb.of(context).muted, height: 1.5)),
      if (wa.ls('stores').length > 1) GroupChannels(wa.ls('stores'), wa: true),   // a merchant's stores and the number each one answers on
      if (on) ..._on(context, wa) else ..._off(context, wa),
      if (msg.isNotEmpty) Msg(msg, ok: msgOk),
    ]);
  }

  // ---------- not connected ----------
  List<Widget> _off(BuildContext context, Json wa) {
    final s = Sb.of(context);
    final me = Me.I.value;
    final svc = me.m('waService');
    final coming = !svc.b('on') && !svc.b('always') ? me.s('waComing') : '';
    final up = coming.isEmpty && wa.b('platformAvailable') ? wa.mOrNull('upsell') : null;
    var blocked = wa.b('platformAvailable') ? wa.s('platformBlocked') : 'ربط الواتساب هيتفعّل قريب.';
    if (coming.isNotEmpty) blocked = 'الواتساب جاي مع باقة «$coming»، ومش محتاج تطلبه لوحده. أول ما الإدارة توافق على طلبك، هتلاقي هنا زرار «📱 اربط واتساب المتجر» على طول.';
    if (up != null) return [_upsell(context, up)];
    return [
      Panel(icon: '💬', title: 'ربط واتساب المتجر', sub: 'اربط رقم واتساب متجرك بـ Sellybot، فأي رسالة توصل للرقم المساعد يرد عليها.', children: [
        if (blocked.isNotEmpty)
          Note('ℹ️ $blocked', color: s.info)
        else ...[
          const Text('الربط في دقيقة، من غير أي حسابات', style: TextStyle(fontWeight: FontWeight.w700)),
          const Steps([
            ('دوس "اربط واتساب المتجر"', 'هنجهّزلك رقم ربط، وتربطه بكود على نفس الموبايل أو بالـ QR من موبايل تاني.'),
            ('اربطه من موبايل المتجر', 'واتساب ← الإعدادات ← الأجهزة المرتبطة ← ربط جهاز.'),
            ('خلاص!', 'المساعد هيبدأ يرد على الرسايل اللي بتوصل لرقم متجرك، وانت لسه تقدر تستخدم الواتساب عادي من موبايلك.'),
          ]),
          BusyButton('📱 اربط واتساب المتجر', expand: true, onPressed: () async {
            _say('');
            try {
              final r = await _post('link');
              if (!mounted) return;
              setState(() => fresh = r);
              await Me.I.reload();
            } catch (e) {
              if (mounted) _say(errText(e));
            }
          }),
        ],
      ]),
    ];
  }

  /// the web's renderLock(…, "wa", up): the WhatsApp service (an add-on), or the plan that has it inside when that one ended
  Widget _upsell(BuildContext context, Json up) {
    if (noSales) {   // the phone: the state only, no price or button (../../core/sales.dart)
      final ended = up.b('addon') && up.s('until').isNotEmpty;
      return CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(
              ended
                  ? '⏳ الواتساب وقف يوم ${date(up.s('until'))}، فالمساعد مش بيرد على واتساب متجرك.'
                  : up.b('renew')
                      ? '⏳ باقتك خلصت، فالمساعد مش بيرد على واتساب متجرك.'
                      : up.b('addon')
                          ? '📱 الواتساب مش شغال على متجرك دلوقتي.'
                          : '🔒 الواتساب مش في باقتك.',
              style: const TextStyle(fontWeight: FontWeight.w600, height: 1.55)),
          if (Me.I.value.m('waService').b('pending')) ...[
            const SizedBox(height: 8),
            Note('⏳ الواتساب بيتفعّل. أول ما يتفعّل، هتلاقي هنا زرار «📱 اربط واتساب المتجر».', color: Sb.of(context).info),
          ],
        ]),
      );
    }
    final s = Sb.of(context);
    final me = Me.I.value;
    final addon = up.b('addon'), ended = addon && up.s('until').isNotEmpty;
    final subTx = me.m('plan').b('expired') ? 'جدّد باقتك' : 'اشترك في باقة';
    // WhatsApp is inside every plan: nothing of its own to buy (the user, 2026-12-17)
    final note = addon
        ? 'بيشتغل مع الباقة وبيتجدد معاها. رسايل الواتساب غير محدودة، وردود المساعد بتتحسب من رصيد باقتك زي الموقع.'
        : up.b('renew')
            ? 'باقة ${up.s('name')} فيها الواتساب، والمدة الجديدة بتكمّل من آخر يوم في اشتراكك.'
            : 'من غير عقود، وتقدر توقف وقت ما تحب.';
    final per = up.i('days') == 30 ? 'في الشهر' : 'لـ ${fmt(up.i('days'))} يوم';
    final pending = me.m('waService').b('pending');
    return CardBox(
      border: const Color(0xFF25D366).withValues(alpha: .5),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: Pill(addon ? (ended ? '${up.b('freeEnded') ? '🎁 الأيام المجانية للواتساب خلصت' : '⏳ الواتساب وقف'} يوم ${date(up.s('until'))}' : '📱 الواتساب جوه كل الباقات') : up.b('renew') ? '⏳ باقتك خلصت' : '🔒 ميزة باقة ${up.s('name')}',
              color: const Color(0xFF1FAE55)),
        ),
        const SizedBox(height: 8),
        Text(ended ? '$subTx ورجّع المساعد يرد على واتساب متجرك' : up.b('renew') ? 'جدّد باقتك ورجّع المساعد يرد على واتساب متجرك' : 'خلّي المساعد يرد على واتساب متجرك وإنت مرتاح',
            style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700, height: 1.4)),
        const SizedBox(height: 6),
        Text('زباينك بيسألوا على واتساب أكتر من أي مكان. المساعد يرد عليهم في ثواني، بنفس داتا متجرك وطريقة كلامك، ليل ونهار، ومايسيبش زبون مستني.', style: TextStyle(color: s.muted, height: 1.55)),
        const SizedBox(height: 8),
        for (final x in const [('⚡', 'يرد في ثواني بدل ما الزبون يستنى ساعات ويمشي'), ('🛒', 'يجاوب على الأسعار والمقاسات والشحن ويتابع الأوردرات'), ('🙋', 'لو رديت إنت بنفسك، بيسكت ويسيبلك المحادثة')])
          Padding(padding: const EdgeInsets.symmetric(vertical: 2), child: Text('${x.$1}  ${x.$2}', style: const TextStyle(height: 1.5))),
        const SizedBox(height: 10),
        if (addon)
          const Text('الواتساب جوه كل الباقات، من غير أي زيادة على سعر الباقة.', style: TextStyle(fontSize: 15.5, fontWeight: FontWeight.w800, height: 1.5))
        else
        Row(crossAxisAlignment: CrossAxisAlignment.end, children: [
          Text(fmt(up.n('price')), style: const TextStyle(fontSize: 26, fontWeight: FontWeight.w800)),
          const SizedBox(width: 6),
          Padding(padding: const EdgeInsets.only(bottom: 4), child: Text('ج.م $per', style: TextStyle(color: s.muted))),
        ]),
        const SizedBox(height: 10),
        if (pending)
          Note('⏳ طلبك وصلنا وبيتراجع. أول ما الإدارة توافق، هتلاقي هنا زرار «📱 اربط واتساب المتجر».', color: s.info)
        else
          FilledButton(
            style: FilledButton.styleFrom(backgroundColor: const Color(0xFF1FAE55)),
            onPressed: () => goTo(context, addon ? '/m/plan?kind=plans' : '/m/plan?kind=${up.b('renew') ? 'renew' : 'upgrade'}'),
            child: Text(addon ? '💎 $subTx' : '${up.b('renew') ? '🔁 جدّد باقة ' : '🚀 رقّي لباقة '}${up.s('name')}'),
          ),
        if (!addon) TextButton(onPressed: () => goTo(context, '/m/plan'), child: const Text('قارن الباقات')),
        Text(note, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.55)),
      ]),
    );
  }

  // ---------- connected ----------
  List<Widget> _on(BuildContext context, Json wa) {
    final s = Sb.of(context);
    final linked = wa.b('linked');
    final live = wa.s('live').toUpperCase();
    final svc = wa.m('service');
    final svcOff = wa.has('service') && !svc.b('on');
    final subTx = Me.I.value.m('plan').b('expired') ? 'جدّد باقتك' : 'اشترك في باقة';
    final relink = wa.b('relink') && !linked && !svcOff;
    final qrNow = !linked && !svcOff && (!relink || qrOpen);
    final warn = svcOff
        ? 'الواتساب وقف${svc.s('until').isNotEmpty ? ' يوم ${date(svc.s('until'))}' : ''}، فالمساعد مش بيرد عليه ومفيش رسايل بتطلع منه.${noSales ? '' : ' الواتساب جوه كل الباقات: $subTx وكل حاجة ترجع زي ما كانت.'}'
        : (relink && qrOpen)
            ? ''
            : wa.s('status').isNotEmpty
                ? wa.s('status')
                : wa.s('liveError');
    String pill, info;
    Color tone;
    if (!linked && svcOff) {
      pill = '⏳ الواتساب واقف';
      info = noSales ? 'لما الواتساب يتفعّل، اربط موبايل المتجر من هنا.' : '$subTx، وبعدها اربط موبايل المتجر.';
      tone = s.warn;
    } else if (relink && !qrOpen) {
      pill = '📵 محتاج تربطه تاني';
      info = 'المساعد واقف على الواتساب لحد ما تربط موبايل المتجر تاني.';
      tone = s.warn;
    } else if (!linked) {
      pill = '📱 مستني تربط الموبايل';
      info = 'اربطه بالكود من نفس الموبايل، أو امسح الـ QR من موبايل تاني، وهيتربط على طول.';
      tone = s.warn;
    } else {
      final n = wa.s('number');
      pill = '${warn.isNotEmpty ? '⚠️ ' : '✅ '}\u2066${n.isNotEmpty ? '+$n' : 'رقم المتجر'}\u2069${live.isNotEmpty ? ' · ${waLive[live] ?? live}' : ''}';
      info = wa.s('lastIncoming').isNotEmpty ? 'آخر رسالة من زبون وصلت ${ago(wa.s('lastIncoming'))}' : 'مربوط ✅ ابعت سؤال لرقم المتجر من موبايل تاني وشوف المساعد بيرد إزاي.';
      tone = warn.isNotEmpty ? s.warn : s.ok;
    }
    return [
      Panel(icon: '💬', title: 'ربط واتساب المتجر', children: [
        Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [Pill(pill, color: tone)]),
        Text(info, style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.5)),
        if (warn.isNotEmpty) Note('⚠️ ${warn.replaceFirst(RegExp(r'^⚠️\s*'), '')}', color: s.warn),
        if (svcOff && !noSales) FilledButton(onPressed: () => goTo(context, '/m/plan?kind=plans'), child: Text('💎 $subTx')),
        if (relink && !qrOpen) FilledButton(onPressed: () => setState(() => qrOpen = true), child: const Text('📷 اربطه تاني')),
        if (qrNow)
          WaLinkBox(
            key: ValueKey('main-${wa.s('instance')}'),
            // the store's own WhatsApp from «متجري» when nothing is linked yet (a merchant's second store has its own number: want)
            phone: localPhone(wa.s('number').isNotEmpty ? wa.s('number') : wa.s('want')),
            pair: (p) => _post('pair', {'phone': p}),
            qr: () => _post('qr'),
            linked: () async => asJson(await Api.I.get('whatsapp.ashx')).b('linked'),
            onLinked: () async {
              if (!mounted) return;
              toast(context, 'اتربط واتساب المتجر 🎉 المساعد هيرد على زباينك من دلوقتي');
              qrOpen = false;
              await Me.I.reload();
              await _reload();
            },
          ),
        if (linked)
          SwitchRow(
          title: 'المساعد بيرد على الواتساب',
          sub: 'اقفله لو عايز ترد بنفسك على كل الرسايل لفترة. الرسايل بتتسجل برضه، فلما ترجّعه يفهم المحادثة.',
          value: wa.b('enabled'),
          onChanged: (v) async {
            _say('');
            try {
              await _post('enable', {'enabled': v});
              if (!mounted) return;
              setState(() => (fresh ??= Map.of(wa))['enabled'] = v);
              toast(this.context, v ? 'المساعد رجع يرد على الواتساب ✅' : 'المساعد وقف رد على الواتساب');
            } catch (e) {
              if (mounted) _say(errText(e));
            }
          },
        ),
        if (linked)
          StatRow([
          (fmt(wa.i('chats30')), '💬 محادثة في آخر 30 يوم', false),
          (fmt(wa.i('replies30')), '🤖 رد من المساعد', false),
          (quietWords(wa.i('pauseMin', 15)), '⏸️ بيسكت لما ترد بنفسك', false),
        ]),
      ]),
      if (linked) _test(context),
      CardBox(
        child: Wrap(spacing: 8, runSpacing: 8, children: [
          if (linked)
            BusyButton('📱 اربط موبايل تاني', ghost: true, onPressed: () async {
              if (!await confirm(context, title: 'تربط موبايل تاني؟', body: 'هنفك الموبايل الحالي عن رقم المتجر، وتربط الموبايل التاني بكود أو بـ QR. المساعد مش هيرد لحد ما تربطه.', ok: 'كمّل', cancel: 'لأ')) return;
              _say('');
              try {
                final r = await _post('unlink');
                if (!mounted) return;
                setState(() => fresh = r);
                await Me.I.reload();
              } catch (e) {
                if (mounted) _say(errText(e));
              }
            }),
          BusyButton('إلغاء الربط', danger: true, ghost: true, onPressed: () async {
            if (!await confirm(context,
                title: 'تفصل الواتساب؟',
                body: 'المساعد هيبطّل يرد على الواتساب، والموبايل هيتفك من الربط، وهنمسح المحادثات المحفوظة عندنا. تقدر تربط تاني في أي وقت.',
                ok: 'افصله',
                cancel: 'سيبه',
                danger: true)) {
              return;
            }
            _say('');
            try {
              await _post('disconnect');
              qrOpen = false;
              await Me.I.reload();
              await _reload();
              if (mounted) _say('اتلغى الربط.', true);
            } catch (e) {
              if (mounted) _say(errText(e));
            }
          }),
        ]),
      ),
    ];
  }

  Widget _test(BuildContext context) => Panel(title: 'جرّب الربط', children: [
        Field(testPhone, 'رقم موبايل للتجربة', hint: '201001234567', keyboard: TextInputType.phone, dir: TextDirection.ltr,
            helper: 'بنبعت رسالة من رقم متجرك للرقم ده، عشان تتأكد إن الإرسال شغال. وبعدين ابعت سؤال لرقم المتجر من موبايل تاني وشوف المساعد بيرد إزاي.'),
        BusyButton('📤 ابعت رسالة تجربة', ghost: true, onPressed: () async {
          final p = phoneTyped(testPhone.text);
          if (p.isEmpty) {
            _say('اكتب رقم موبايل تبعتله رسالة التجربة.');
            return;
          }
          _say('');
          try {
            await _post('test', {'phone': p});
            if (mounted) _say('✅ اتبعتت! لو ماوصلتش خلال دقيقة، اتأكد إن موبايل المتجر متصل بالنت.', true);
          } catch (e) {
            if (mounted) _say(errText(e));
          }
        }),
      ]);
}
