// Phase 10: «تيليجرام», api/tg-admin.ashx (TgAdminHandler in Telegram.cs), the same as admin.html's data-page="tg":
//   - Sellybot's manager bot, which makes each owner's bot (Telegram's managed bots): POST manager {token} («حفظ والتأكد منه»;
//     an empty box checks the saved bot again) and POST clear {} («شيل البوت»), with a link to @BotFather
//   - its state: the bot, «عمل بوتات للتجار», the webhook
//   - «بوتات المتاجر»: every store's bot (read only), 10 a page from the server with a search (?page=&q=, like the web's tgPage /
//     #tgQ), sent with every call, the POSTs too
// Every POST answers with the whole state, shown as it is (like renderTgAdmin). The token is never kept in the app.
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../shops/page_top.dart';
import '../wa/widgets.dart' show PageNav;

class TgScreen extends StatefulWidget {
  const TgScreen({super.key});
  @override
  State<TgScreen> createState() => _TgScreenState();
}

class _TgScreenState extends State<TgScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  /// the state an action answered with (newer than what LoadView loaded; cleared by the next load)
  Json? fresh;

  final token = TextEditingController();

  /// the form's error line (the web's #tgMsg)
  String msg = '';

  /// the bots' page and search (the web's tgPage / #tgQ)
  int page = 1;
  String q = '';
  final botsKey = GlobalKey();

  Map<String, String> get _qs => {'page': '$page', 'q': q};

  @override
  void dispose() {
    token.dispose();
    super.dispose();
  }

  Future<Json> _load() async {
    final d = asJson(await Api.I.get('tg-admin.ashx', q: _qs));
    fresh = null;
    page = d.i('page', 1);
    return d;
  }

  Future<void> _post(String action, Json body) async {
    final d = asJson(await Api.I.post('tg-admin.ashx', body, q: {'action': action, ..._qs}));
    if (mounted) {
      setState(() {
        fresh = d;
        page = d.i('page', 1);
      });
    }
  }

  /// another page / search of the stores' bots; a new page brings the list's top back into view when it is above the screen
  Future<void> _list({int? toPage, String? search}) async {
    setState(() {
      if (search != null) q = search;
      page = toPage ?? 1;
    });
    await key.currentState?.reload();
    if (toPage != null) pageTop(botsKey);
  }

  Future<void> _save() async {
    setState(() => msg = '');
    try {
      await _post('manager', {'token': token.text.trim()});
      token.clear();
      if (mounted) toast(context, 'اتحفظ ✓');
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    }
  }

  Future<void> _clear() async {
    final go = await confirm(context, title: 'تشيل بوت Sellybot؟', body: 'التجار مش هيقدروا يعملوا بوت بضغطة لحد ما تحط بوت تاني. البوتات المربوطة هتفضل شغالة.', ok: 'شيله', cancel: 'سيبه', danger: true);
    if (!go) return;
    await _post('clear', {});
    if (mounted) toast(context, 'اتشال ✓');
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'تيليجرام',
      actions: [IconButton(tooltip: 'تحديث', icon: const Icon(Icons.refresh_rounded), onPressed: () => key.currentState?.reload())],
      body: LoadView<Json>(
        key: key,
        load: _load,
        builder: (context, data, reload) {
          final d = fresh ?? data;
          return Items([_form(context, d), _state(context, d), _bots(context, d)]);
        },
      ),
    );
  }

  // ---------- «بوت Sellybot اللي بيعمل بوتات التجار» ----------
  Widget _form(BuildContext context, Json d) {
    final s = Sb.of(context);
    final m = d.mOrNull('manager');
    Widget step(String n, String t) => Padding(
          padding: const EdgeInsets.only(top: 6),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('$n. ', style: TextStyle(color: s.muted, fontWeight: FontWeight.w700)),
            Expanded(child: Text(t, style: TextStyle(color: s.muted, fontSize: 13, height: 1.6))),
          ]),
        );
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('بوت Sellybot اللي بيعمل بوتات التجار', style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        Text('التاجر بيدوس «اعمل بوت متجرك» في لوحته، يفتح البوت ده، ويعمل بوت لمتجره بضغطة (ميزة Managed Bots في تيليجرام)، وبيتربط لوحده. من غير البوت ده، التجار بيربطوا بالتوكن من @BotFather بنفسهم.',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
        const SizedBox(height: 4),
        step('١', 'افتح @BotFather وابعتله /newbot. سمّيه مثلًا «Sellybot»، ويوزرنيم آخره bot.'),
        step('٢', 'انسخ التوكن اللي بيبعته وحطه هنا ودوس «حفظ والتأكد منه». بنشغّل إدارة البوتات (Bot Management Mode) ونربط الرسايل لوحدنا.'),
        step('٣', 'لو «عمل بوتات للتجار» فضل ❌: من @BotFather افتح الـ Mini App ← البوت ← Settings، وشغّل Bot Management Mode، وبعدين دوس «حفظ والتأكد منه» تاني.'),
        const SizedBox(height: 8),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: OutlinedButton.icon(onPressed: () => openUrl(context, 'https://t.me/BotFather'), icon: const Icon(Icons.open_in_new_rounded, size: 18), label: const Text('افتح @BotFather')),
        ),
        const SizedBox(height: 12),
        Field(token, 'توكن البوت', hint: 'سيبه فاضي لو مش هتغيّره', obscure: true, dir: TextDirection.ltr, maxLength: 120),
        if (msg.isNotEmpty) ...[
          const SizedBox(height: 6),
          Text(msg, style: TextStyle(color: s.err, fontWeight: FontWeight.w600, height: 1.5)),
        ],
        const SizedBox(height: 10),
        Wrap(spacing: 8, runSpacing: 8, children: [
          BusyButton('حفظ والتأكد منه', onPressed: _save),
          if (m != null) BusyButton('شيل البوت', ghost: true, danger: true, onPressed: _clear),
        ]),
      ]),
    );
  }

  // ---------- «الحالة» ----------
  Widget _state(BuildContext context, Json d) {
    final s = Sb.of(context);
    final m = d.mOrNull('manager'), h = d.m('hook');
    final err = h.s('error');
    final hook = m == null
        ? '—'
        : h.b('set')
            ? (err.isNotEmpty ? '⚠️ $err' : 'شغال ✅')
            : '⚠️ مش متظبط${err.isNotEmpty ? ': $err' : ''}';
    final hint = m == null
        ? 'من غير البوت ده، زرار «اعمل بوت متجرك» مش بيظهر للتجار، وبيربطوا بالتوكن بس.'
        : m.b('manage')
            ? 'التجار بيشوفوا «اعمل بوت متجرك» في لوحتهم ← تيليجرام.'
            : 'شغّل Bot Management Mode من @BotFather (الخطوة ٣)، وبعدين «حفظ والتأكد منه». لحد كده التجار بيربطوا بالتوكن بس.';
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('الحالة', style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
        const SizedBox(height: 6),
        InfoRow('البوت',
            child: m == null
                ? const Text('مش متظبط', style: TextStyle(fontWeight: FontWeight.w500))
                : InkWell(
                    onTap: () => openUrl(context, 'https://t.me/${m.s('username')}'),
                    child: Text('@${m.s('username')}', textDirection: TextDirection.ltr, style: TextStyle(color: s.info, fontWeight: FontWeight.w600)),
                  )),
        InfoRow('عمل بوتات للتجار', value: m == null ? '—' : (m.b('manage') ? 'شغال ✅' : '❌ مقفول')),
        InfoRow('استقبال الرسايل (Webhook)', value: hook),
        const SizedBox(height: 8),
        Text(hint, style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
      ]),
    );
  }

  // ---------- «بوتات المتاجر» ----------
  Widget _bots(BuildContext context, Json d) {
    final s = Sb.of(context);
    final rows = d.ls('links');
    return Section(
      key: botsKey,
      title: 'بوتات المتاجر',
      children: [
        SearchBox(hint: 'اسم المتجر أو البوت', initial: q, delay: const Duration(milliseconds: 350), onChanged: (v) => _list(search: v)),
        ...rows.isEmpty
          ? [CardBox(child: EmptyState(q.trim().isNotEmpty ? 'مفيش بوتات مطابقة للبحث.' : 'لسه محدش ربط بوت.', icon: '🤖'))]
          : [
              for (final l in rows)
                CardBox(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          InkWell(
                            onTap: () => openUrl(context, 'https://t.me/${l.s('username')}'),
                            child: Text('@${l.s('username')}', textDirection: TextDirection.ltr, style: TextStyle(color: s.info, fontWeight: FontWeight.w700, fontSize: 15)),
                          ),
                          if (l.s('name').isNotEmpty) Text(l.s('name'), style: TextStyle(color: s.muted, fontSize: 13)),
                        ]),
                      ),
                      const SizedBox(width: 8),
                      !l.b('enabled')
                          ? const Pill('متوقف')
                          : l.s('status').isNotEmpty
                              ? Flexible(child: Pill(l.s('status'), color: s.warn))
                              : Pill('شغال ✅', color: s.ok),
                    ]),
                    const SizedBox(height: 6),
                    InfoRow('المتجر',
                        child: Wrap(spacing: 6, crossAxisAlignment: WrapCrossAlignment.center, alignment: WrapAlignment.end, children: [
                          Text(l.s('store'), style: const TextStyle(fontWeight: FontWeight.w600)),
                          Text(l.s('slug'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12)),
                        ])),
                    InfoRow('اتعمل', value: l.b('managed') ? 'بضغطة من Sellybot' : 'بالتوكن'),
                    InfoRow('آخر رد', value: l.s('lastAt').isEmpty ? '—' : dateTime(l.s('lastAt'))),
                  ]),
                ),
            ],
        PageNav(page: d.i('page', 1), pages: d.i('pages', 1), total: d.i('total'), say: (k) => '${fmt(k)} بوت', onGo: (pg) => _list(toPage: pg)),
      ],
    );
  }
}
