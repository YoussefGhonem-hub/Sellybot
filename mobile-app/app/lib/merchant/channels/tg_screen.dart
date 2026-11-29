// /m/tg «تيليجرام» (api/telegram.ashx, TelegramHandler in Telegram.cs), the web's data-panel="telegram" (renderTg):
//   - not linked: «✈️ اعمل بوت متجرك على تيليجرام» (start) opens the t.me link in Telegram, then the state is asked for every 3 s
//     (for 15 minutes, while the app is in front) until the new bot links itself; or a @BotFather token (token {token}); only the
//     token when the one-tap way isn't on (auto false)
//   - linked: the bot, «المساعد بيرد على تيليجرام» (enable), the numbers, its link to share, «افتح البوت وجرّب», «🔄 جدّد الربط»
//     (refresh) when it has a problem, «إلغاء الربط» (unlink, red)
import 'package:material_ui/material_ui.dart';

import '../../core/sales.dart';
import '../../ui/kit.dart';
import 'common.dart';

class MTgScreen extends StatefulWidget {
  const MTgScreen({super.key});
  @override
  State<MTgScreen> createState() => _MTgScreenState();
}

class _MTgScreenState extends State<MTgScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final token = TextEditingController();
  Json? fresh;
  String tokenMsg = '';
  DateTime? pollUntil;
  late final Poll poll = Poll(const Duration(seconds: 3), _tick);

  @override
  void dispose() {
    poll.dispose();
    token.dispose();
    super.dispose();
  }

  Future<Json> _load() async {
    final d = asJson(await Api.I.get('telegram.ashx'));
    fresh = null;
    _maybePoll(d);
    return d;
  }

  void _maybePoll(Json d) {
    final st = d.m('start');
    if (d.mOrNull('link') == null && st.b('open')) {
      pollUntil ??= DateTime.now().add(const Duration(minutes: 15));
      if (!poll.running) poll.start(now: false);
    }
  }

  Future<bool> _tick() async {
    if (!mounted || pollUntil == null || DateTime.now().isAfter(pollUntil!)) {
      pollUntil = null;
      return false;
    }
    Json d;
    try {
      d = asJson(await Api.I.get('telegram.ashx'));
    } catch (_) {
      return true;
    }
    if (!mounted) return false;
    final had = (fresh ?? key.currentState?.data)?.mOrNull('link') != null;
    setState(() => fresh = d);
    if (d.mOrNull('link') != null) {
      pollUntil = null;
      if (!had) toast(context, '✅ البوت اتربط! المساعد بيرد على تيليجرام من دلوقتي.');
      return false;
    }
    if (!d.m('start').b('open')) {
      pollUntil = null;
      return false;
    }
    return true;
  }

  Future<bool> _post(String action, Json body, String? ok) async {
    try {
      final d = asJson(await Api.I.post('telegram.ashx', body, q: {'action': action}));
      if (!mounted) return true;
      setState(() => fresh = d);
      if (ok != null) toast(context, ok);
      return true;
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
      return false;
    }
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'تيليجرام',
        actions: [IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: () => key.currentState?.reload())],
        body: LoadView<Json>(key: key, load: _load, builder: (context, d, reload) => _page(context, fresh ?? d)),
      );

  Widget _page(BuildContext context, Json tg) {
    final s = Sb.of(context);
    final l = tg.mOrNull('link');
    return Items([
      Text('بوت تيليجرام باسم متجرك، والمساعد يرد فيه على زباينك بنفس داتا متجرك وطريقة كلامه.', style: TextStyle(color: s.muted, height: 1.55)),
      const Expand(
        title: 'إزاي بيشتغل؟',
        child: Steps([
          ('بوت باسم متجرك، بضغطة', 'بتعمله من هنا في أقل من دقيقة، وبيبقى ملكك على حساب تيليجرام بتاعك.'),
          ('رد في ثواني', 'أي حد يكلّم البوت، المساعد يرد عليه من داتا متجرك، ويفهم كمان صور المنتجات.'),
          ('لينك لزباينك', 'حط لينك البوت على صفحتك أو في البايو. الزبون يدوس «Start» ويسأل على طول.'),
          ('من نفس رصيدك', 'كل رد بيتحسب رسالة من رصيد باقتك، زي الموقع والواتساب بالظبط.'),
        ]),
      ),
      Panel(
        icon: '✈️',
        title: 'بوت متجرك على تيليجرام',
        sub: 'الزباين بيكلّموه، والمساعد بيرد.',
        children: l == null ? _off(context, tg) : _on(context, tg, l),
      ),
      Text('على تيليجرام مفيش حد 24 ساعة زي فيسبوك، بس البوت مايقدرش يبدأ الكلام: الزبون هو اللي بيفتح البوت ويدوس «Start». البوت بيرد في المحادثات الخاصة بس، مش في الجروبات.',
          style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
    ]);
  }

  List<Widget> _off(BuildContext context, Json tg) {
    final s = Sb.of(context);
    final st = tg.m('start');
    final allowed = tg.b('allowed');
    return [
      if (st.s('error').isNotEmpty && !st.b('open')) Note('⚠️ ${st.s('error')}', color: s.warn),
      if (!tg.b('auto'))
        ..._manual(context, allowed)
      else ...[
        if (st.b('open') && st.s('url').isNotEmpty)
          Note(
            '${st.b('started') ? '⏳ فاضل تدوس «🤖 اعمل بوت متجرك» في تيليجرام، وبعدين «Create»' : '⏳ مستنيينك في تيليجرام: دوس «Start»'}\n'
            'أول ما البوت يتعمل هيتربط هنا لوحده، والصفحة دي هتتحدث لوحدها. لو تيليجرام مافتحش، دوس «✈️ افتح تيليجرام».',
            color: s.info,
            action: TextButton(onPressed: () => openUrl(context, st.s('url')), child: const Text('✈️ افتح تيليجرام')),
          ),
        const Steps([
          ('دوس الزرار ده، هيفتحلك تيليجرام.', ''),
          ('دوس «Start»، وبعدين الزرار اللي هيظهرلك تحت «🤖 اعمل بوت متجرك».', ''),
          ('سيب الاسم زي ما هو أو غيّره، ودوس «Create». وخلاص! البوت بيتربط بمتجرك لوحده.', ''),
        ]),
        BusyButton('${allowed ? '' : '🔒 '}✈️ اعمل بوت متجرك على تيليجرام', expand: true, onPressed: () async {
          if (!allowed) {
            toast(context, 'باقتك مش فيها المساعد على تيليجرام.', error: true);
            return;
          }
          try {
            final d = asJson(await Api.I.post('telegram.ashx', <String, dynamic>{}, q: {'action': 'start'}));
            if (!mounted) return;
            setState(() => fresh = d);
            final url = d.m('start').s('url');
            if (url.isNotEmpty) await openUrl(this.context, url);
            pollUntil = DateTime.now().add(const Duration(minutes: 15));
            poll.stop();
            poll.start(now: false);
          } catch (e) {
            if (mounted) toast(this.context, errText(e), error: true);
          }
        }),
        Expand(
          title: 'عندك بوت قبل كده؟ اربطه بالتوكن',
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: _manual(context, allowed)),
        ),
      ],
    ];
  }

  /// «اربطه بالتوكن»: a bot they made themselves with @BotFather
  List<Widget> _manual(BuildContext context, bool allowed) {
    final s = Sb.of(context);
    return [
      Steps([
        ('افتح \u2068@BotFather\u2069 على تيليجرام وابعتله \u2068/newbot\u2069', ''),
        ('اكتب اسم متجرك، وبعدين يوزرنيم للبوت آخره bot (مثلًا \u2068noor_store_bot\u2069).', ''),
        ('هيبعتلك رسالة فيها التوكن (شكله \u2068123456789:AAH…\u2069). انسخه وحطه هنا.', 'ولو البوت معمول قبل كده: ابعتله \u2068/mybots\u2069 واختار البوت ← API Token.'),
      ]),
      Align(alignment: AlignmentDirectional.centerStart, child: TextButton(onPressed: () => openUrl(context, 'https://t.me/BotFather'), child: const Text('افتح \u2068@BotFather\u2069 ↗'))),
      Field(token, 'توكن البوت', hint: '123456789:AAH…', obscure: true, dir: TextDirection.ltr),
      const SizedBox(height: 8),
      BusyButton('🔗 اربط البوت', onPressed: () async {
        final t = token.text.trim();
        setState(() => tokenMsg = '');
        if (t.isEmpty) {
          setState(() => tokenMsg = 'حط التوكن الأول: هتلاقيه في رسالة \u2068@BotFather\u2069 بعد ما البوت يتعمل.');
          return;
        }
        if (!allowed) {
          toast(context, 'باقتك مش فيها المساعد على تيليجرام.', error: true);
          return;
        }
        try {
          final d = asJson(await Api.I.post('telegram.ashx', {'token': t}, q: {'action': 'token'}));
          if (!mounted) return;
          token.clear();
          setState(() => fresh = d);
          toast(this.context, '✅ البوت اتربط! المساعد بيرد على تيليجرام من دلوقتي.');
        } catch (e) {
          if (mounted) setState(() => tokenMsg = errText(e));
        }
      }),
      Text('التوكن بيتحفظ متشفّر. ولو البوت ده شغال مع خدمة تانية، هيبطّل يستقبل رسايلها ويبقى للمساعد بس.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
      if (tokenMsg.isNotEmpty) Msg(tokenMsg),
    ];
  }

  List<Widget> _on(BuildContext context, Json tg, Json l) {
    final s = Sb.of(context);
    final stats = <String>[if (l.s('lastAt').isNotEmpty) 'آخر رد: ${ago(l.s('lastAt'))}', tg.i('chats7d') > 0 ? '${fmt(tg.i('chats7d'))} زبون كلّموا البوت آخر 7 أيام' : 'لسه محدش كلّم البوت من ساعة الربط'];
    return [
      Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
        Pill(l.b('enabled') ? '✅ مربوط' : '⏸️ متوقف', color: l.b('enabled') ? s.ok : s.warn),
        Text('@${l.s('username')}', textDirection: TextDirection.ltr, style: const TextStyle(fontWeight: FontWeight.w700)),
        if (l.s('name').isNotEmpty) Text(l.s('name'), style: TextStyle(color: s.muted)),
      ]),
      if (l.s('status').isNotEmpty) Note(l.s('status'), color: s.warn),
      if (!tg.b('allowed'))
        Note('🔒 باقتك مش فيها المساعد على تيليجرام، فهو مش بيرد هناك.', color: s.warn, action: noSales ? null : TextButton(onPressed: () => goTo(context, '/m/plan'), child: const Text('شوف الباقات'))),
      SwitchRow(
        title: 'المساعد بيرد على تيليجرام',
        sub: 'اقفله لو عايز توقّف ردوده في البوت لفترة. الرسايل بتتسجل برضه، فلما ترجّعه يفهم المحادثة.',
        value: l.b('enabled'),
        onChanged: (v) => _post('enable', {'enabled': v}, v ? 'المساعد رجع يرد على تيليجرام ✅' : 'المساعد وقف على تيليجرام'),
      ),
      Text(stats.join(' · '), style: TextStyle(color: s.muted, fontSize: 13)),
      if (l.s('url').isNotEmpty) ...[
        const Text('لينك البوت لزباينك: حطه على صفحتك وفي البايو', style: TextStyle(fontWeight: FontWeight.w600)),
        CopyBox(l.s('url'), share: true),
        Text('تقدر تغيّر اسم البوت وصورته ووصفه من \u2068@BotFather\u2069 ← \u2068/mybots\u2069.', style: TextStyle(color: s.muted, fontSize: 12.5)),
      ],
      Wrap(spacing: 8, runSpacing: 8, children: [
        if (l.s('url').isNotEmpty) OutlinedButton(onPressed: () => openUrl(context, l.s('url')), child: const Text('✈️ افتح البوت وجرّب')),
        if (l.s('status').isNotEmpty) BusyButton('🔄 جدّد الربط', ghost: true, onPressed: () => _post('refresh', {}, '✅ اتجدد').then((_) {})),
        BusyButton('إلغاء الربط', ghost: true, danger: true, onPressed: () async {
          if (!await confirm(context,
              title: 'تلغي ربط البوت؟',
              body: 'المساعد هيبطّل يرد في البوت @${l.s('username')}، والمحادثات اللي اتحفظت منه هتتمسح. البوت نفسه هيفضل على حسابك في تيليجرام.',
              ok: 'الغي الربط',
              cancel: 'سيبه',
              danger: true)) {
            return;
          }
          await _post('unlink', {}, 'الربط اتلغى');
        }),
      ]),
    ];
  }
}
