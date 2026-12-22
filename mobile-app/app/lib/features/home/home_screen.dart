// Phase 1: «الرئيسية», GET superadmin.ashx?action=overview, the same numbers as admin.html's home:
// 8 KPIs, «📅 اللي سجّلوا يوم بيوم» (signups_card.dart), «الإيرادات مقابل تكلفة Claude» (6 months), «أكتر المتاجر استهلاكًا», «آخر الاشتراكات», «تذاكر محتاجة رد»,
// and the bars for the background jobs and the WhatsApp server when something is wrong; a red «🎯 من الإعلان للاشتراك» alert
// (funnel&days=7&brief=1, like the web's #croWarn) puts its card on top, and merchants who answered «ظبطهولي» and weren't called yet
// (Badges callsAsked, the web's #clWarn) put theirs under it.
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../core/session.dart';
import '../../core/signalr.dart';
import '../../ui/charts.dart';
import '../../ui/kit.dart';
import '../../ui/new_year.dart';
import '../merchants/funnel_screen.dart' show croAr;
import 'signups_card.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});
  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  StreamSubscription<Json>? sub;
  /// «🎯 من الإعلان للاشتراك» for the last 7 days (funnel&brief=1, like the web's croBadge): a red alert → the card on top
  Json? cro;
  DateTime? croAt;
  /// merchants who answered «ظبطهولي» and weren't called yet (Badges callsAsked, live): > 0 → their card under the CRO one
  int callsAsked = Badges.I.n('callsAsked');

  @override
  void initState() {
    super.initState();
    // a new request or ticket arrives live: the numbers here follow
    sub = Live.I.events.stream.listen((_) => key.currentState?.reload());
    Badges.I.addListener(_onBadges);
  }

  void _onBadges() {
    final n = Badges.I.n('callsAsked');
    if (mounted && n != callsAsked) setState(() => callsAsked = n);
  }

  /// on its own, after the home's numbers: a failure (an older server, a slow query) only leaves the card out.
  /// At most once a minute, since a live request or ticket reloads the home.
  void _loadCro() {
    final now = DateTime.now();
    if (croAt != null && now.difference(croAt!).inSeconds < 60) return;
    croAt = now;
    Api.I.sa('funnel', q: {'days': '7', 'brief': '1'}).then((d) {
      if (mounted) setState(() => cro = d);
    }).catchError((_) {});
  }

  @override
  void dispose() {
    sub?.cancel();
    Badges.I.removeListener(_onBadges);
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Scaffold(
      appBar: AppBar(
        title: ListenableBuilder(
          listenable: Session.I,
          builder: (_, _) => Row(children: [
            Avatar(Session.I.username, size: 32),
            const SizedBox(width: 10),
            Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Text('الرئيسية'),
              Text(Session.I.username, style: TextStyle(fontSize: 12.5, color: s.muted, fontWeight: FontWeight.w400)),
            ])),
          ]),
        ),
        actions: const [NotifBell(), LiveDot(), SizedBox(width: 8)],
      ),
      body: LoadView<Json>(
        key: key,
        load: () async {
          final o = await Api.I.sa('overview');
          Badges.I.refresh();
          _loadCro();
          return o;
        },
        builder: (context, o, reload) => Items([
          const NewYearBanner(),   // «2027» (ui/new_year.dart)
          if (Session.I.defaultPassword)
            Note('انت داخل بالباسورد الافتراضي. غيّره دلوقتي علشان محدش تاني يقدر يدخل.', color: s.warn, icon: '⚠️',
                action: TextButton(onPressed: () => context.push('/settings/password'), child: const Text('غيّر الباسورد'))),
          ?_croCard(context),
          ?_callsCard(context),
          ..._warnings(context, o),
          KpiGrid(_kpis(context, o)),
          // «📅 اللي سجّلوا يوم بيوم» (an older server sends no signups: no card)
          if (o.mOrNull('signups') case final su?) SignupsCard(su),
          CardBox(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Text('الإيرادات مقابل تكلفة Claude', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
              Text('آخر ٦ شهور · اضغط على العمود تشوف رقمه', style: TextStyle(color: s.muted, fontSize: 12.5)),
              const SizedBox(height: 12),
              MonthBars(
                monthsYm: o.ls('series').map((x) => x.s('month')).toList(),
                a: o.ls('series').map((x) => x.n('revenue')).toList(),
                b: o.ls('series').map((x) => x.n('costEgp')).toList(),
                aLabel: 'الإيرادات',
                bLabel: 'تكلفة Claude',
                format: (v) => money(v),
              ),
            ]),
          ),
          Section(
            title: 'أكتر المتاجر استهلاكًا',
            sub: 'الشهر ده، والمشترك من يوم ما باقته بدأت',
            children: o.ls('topStores').isEmpty
                ? [const CardBox(child: EmptyState('لسه مفيش استهلاك الشهر ده', icon: '🌱'))]
                : [
                    for (final t in o.ls('topStores'))
                      CardBox(
                        onTap: () => context.push('/stores/${t.i('id')}?tab=usage'),
                        child: Row(children: [
                          Avatar(t.s('name'), size: 34),
                          const SizedBox(width: 10),
                          Expanded(
                            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                              Text(t.s('name'), style: const TextStyle(fontWeight: FontWeight.w600)),
                              const SizedBox(height: 6),
                              UsageBar(_use(t).toDouble()),
                              const SizedBox(height: 4),
                              Text('${t.b('trial') ? 'تجربة مجانية · ' : t.s('plan').isNotEmpty ? '${t.s('plan')} · ' : ''}${fmt(t.i('messages'))}${!t.b('unlimited') && t.i('msgLimit') > 0 ? ' من ${fmt(t.i('msgLimit'))}' : ''} رسالة · ${fmt(t.n('costEgp'), 2)} ج.م · ${t.b('unlimited') ? 'بلا حد' : pct(_use(t))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                            ]),
                          ),
                        ]),
                      ),
                  ],
          ),
          Section(
            title: 'آخر الاشتراكات',
            trailing: TextButton(onPressed: () => context.push('/subs'), child: const Text('الكل')),
            children: o.ls('recentSubs').isEmpty
                ? [const CardBox(child: EmptyState('لسه مفيش اشتراكات. سجّل أول اشتراك من صفحة المتاجر.', icon: '🧾'))]
                : [
                    for (final x in o.ls('recentSubs'))
                      CardBox(
                        child: Row(children: [
                          Container(width: 34, height: 34, alignment: Alignment.center, decoration: BoxDecoration(color: s.ok.withValues(alpha: .15), shape: BoxShape.circle), child: Text('✓', style: TextStyle(color: s.ok, fontWeight: FontWeight.w700))),
                          const SizedBox(width: 10),
                          Expanded(
                            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                              Text(x.s('store'), style: const TextStyle(fontWeight: FontWeight.w600)),
                              Text('${x.s('plan')} · ${ago(x.s('at'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                            ]),
                          ),
                          Text(money(x.n('paid')), style: const TextStyle(fontWeight: FontWeight.w700)),
                        ]),
                      ),
                  ],
          ),
          Section(
            title: 'تذاكر محتاجة رد',
            trailing: TextButton(onPressed: () => context.go('/inbox?tab=tickets'), child: const Text('الكل')),
            children: o.ls('recentTickets').isEmpty
                ? [const CardBox(child: EmptyState('مفيش تذاكر مستنية', icon: '🎉'))]
                : [
                    for (final t in o.ls('recentTickets'))
                      CardBox(
                        onTap: () => context.push('/tickets/${t.i('id')}'),
                        child: Row(children: [
                          Container(width: 34, height: 34, alignment: Alignment.center, decoration: BoxDecoration(color: s.info.withValues(alpha: .15), shape: BoxShape.circle), child: const Text('💬')),
                          const SizedBox(width: 10),
                          Expanded(
                            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                              Text(t.s('subject'), maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
                              Text('${t.s('store')} · ${ago(t.s('updated'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                            ]),
                          ),
                          ticketPill(context, t.s('status')),
                        ]),
                      ),
                  ],
          ),
        ]),
      ),
    );
  }

  int _use(Json t) => t.b('unlimited') ? 0 : t.i('msgLimit') > 0 ? pctOf(t.n('messages'), t.n('msgLimit')) : pctOf(t.n('used'), t.n('limit'));

  List<Widget> _kpis(BuildContext context, Json o) {
    final s = Sb.of(context);
    final profit = o.n('profitMonth');
    return [
      Kpi(icon: '💰', label: 'إيرادات الشهر', value: money(o.n('revenueMonth')), sub: 'إجمالي كل الوقت: ${money(o.n('revenueTotal'))}', color: s.brand, onTap: () => context.push('/money')),
      Kpi(icon: '🤖', label: 'تكلفة Claude الشهر ده', value: '${fmt(o.n('costEgpMonth'), 2)} ج.م', sub: '≈ ${fmt(o.n('costUsdMonth'), 3)}\$ · الدولار بـ ${fmt(o.n('usdRate'), 2)}'),
      Kpi(icon: '📈', label: 'صافي الربح الشهر ده', value: money(profit), sub: 'الإيرادات − تكلفة Claude', color: profit >= 0 ? s.ok : s.err),
      Kpi(icon: '💬', label: 'رسائل الشهر ده', value: fmt(o.n('messagesMonth')), sub: 'على كل المتاجر'),
      Kpi(icon: '🏪', label: 'المتاجر', value: fmt(o.n('stores')), sub: '+${fmt(o.n('newStores'))} الشهر ده', onTap: () => context.go('/stores')),
      Kpi(icon: '✅', label: 'اشتراكات شغالة', value: fmt(o.n('activeSubs')), sub: '${fmt(o.n('expired'))} اشتراك خلص'),
      Kpi(icon: '⏳', label: 'هتخلص خلال ٧ أيام', value: fmt(o.n('expiringSoon')), sub: 'كلّمهم يجددوا', onTap: () => context.go('/stores')),
      Kpi(icon: '🎧', label: 'تذاكر محتاجة رد', value: fmt(o.n('openTickets')), sub: o.i('openTickets') > 0 ? 'ردّ عليهم بسرعة' : 'مفيش حاجة مستنية 👌', onTap: () => context.go('/inbox?tab=tickets')),
    ];
  }

  /// the web's #croWarn: «🎯 فيه ٣ مشاكل في التحويل: (the first red title) · و٢ تانية» → «من الإعلان للاشتراك». Amber alone: nothing.
  Widget? _croCard(BuildContext context) {
    final red = (cro?.ls('alerts') ?? const <Json>[]).where((a) => a.s('level') == 'red').toList();
    if (red.isEmpty) return null;
    final s = Sb.of(context);
    final n = red.length;
    final head = n == 1 ? 'فيه مشكلة في التحويل' : n == 2 ? 'فيه مشكلتين في التحويل' : 'فيه ${fmt(n)} مشاكل في التحويل';
    final t = '$head: ${croAr(red.first.s('title'))}${n > 1 ? ' · و${fmt(n - 1)} تانية' : ''}';
    void open() => context.push('/merchants/cro');
    return Material(
      key: const ValueKey('croWarn'),
      type: MaterialType.transparency,
      child: InkWell(
        borderRadius: BorderRadius.circular(14),
        onTap: open,
        child: Note(t, color: s.err, icon: '🎯', action: TextButton(onPressed: open, child: const Text('التفاصيل'))),
      ),
    );
  }

  /// the web's #clWarn: «📞 تاجرين طلبوا «ظبطهولي» ومستنيين حد من الفريق يكلّمهم» → «تجارب محتاجة مكالمة» (TrialCalls.cs)
  Widget? _callsCard(BuildContext context) {
    final n = callsAsked;
    if (n <= 0) return null;
    final s = Sb.of(context);
    final who = n == 1 ? 'تاجر طلب «ظبطهولي»' : n == 2 ? 'تاجرين طلبوا «ظبطهولي»' : '${fmt(n)} تجار طلبوا «ظبطهولي»';
    void open() => context.push('/merchants/calls');
    return Material(
      key: const ValueKey('callsWarn'),
      type: MaterialType.transparency,
      child: InkWell(
        borderRadius: BorderRadius.circular(14),
        onTap: open,
        child: Note('$who ومستنيين حد من الفريق يكلّمهم يظبطلهم المساعد.', color: s.warn, icon: '📞', action: TextButton(onPressed: open, child: const Text('افتح القايمة'))),
      ),
    );
  }

  List<Widget> _warnings(BuildContext context, Json o) {
    final s = Sb.of(context);
    final out = <Widget>[];
    final j = o.mOrNull('jobs');
    if (j != null && j.has('last')) {
      final stopped = !j.has('lastMin') || j.n('lastMin') > 20;
      String? t;
      if (stopped) {
        t = 'الشغل التلقائي واقف من ${minutesAr(j.n('lastMin'))}. التذكيرات والتنبيهات والعروض مش بتتبعت.';
      } else if (j.n('gap24') >= 60) {
        t = 'الشغل التلقائي وقف ${minutesAr(j.n('gap24'))} في آخر ٢٤ ساعة (من ${weekdayTime(j.s('gap24At'))})، ودلوقتي شغال.';
      }
      if (t != null) out.add(Note(t, color: stopped ? s.err : s.warn, icon: '⏱️', action: TextButton(onPressed: () => context.push('/settings/jobs'), child: const Text('افتح'))));
    }
    final w = o.mOrNull('waBridge');
    if (w != null) {
      String? t;
      if (w.s('downSince').isNotEmpty) {
        t = 'سيرفر الواتساب مش بيرد ${ago(w.s('downSince'))}. رسايل الواتساب مش بتوصل ومش بتطلع لحد ما يرجع.';
      } else if (w.i('lost') > 0) {
        t = '${fmt(w.i('lost'))} رقم واتساب اتفصل من الموبايل. أصحاب المتاجر شايفين تنبيه يربطوه تاني بالـ QR.';
      }
      if (t != null) out.add(Note(t, color: s.err, icon: '📵', action: TextButton(onPressed: () => context.push('/wa'), child: const Text('افتح'))));
    }
    return out;
  }
}

/// the ticket's state like the web's tkPill
Widget ticketPill(BuildContext context, String status) {
  final s = Sb.of(context);
  return status == 'open' ? Pill('محتاجة رد', color: s.warn) : status == 'answered' ? Pill('اترد عليها', color: s.ok) : const Pill('مقفولة');
}

/// a small dot that says whether the live connection is on (green), trying (orange) or off (grey); tap = what it means
class LiveDot extends StatelessWidget {
  const LiveDot({super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return ValueListenableBuilder<LiveState>(
      valueListenable: Live.I.state,
      builder: (context, st, _) {
        final c = st == LiveState.live ? s.ok : st == LiveState.off ? s.muted : s.warn;
        final t = st == LiveState.live
            ? 'متصل مباشر: الطلبات والتذاكر الجديدة بتوصلك على طول.'
            : st == LiveState.off
                ? 'الاتصال المباشر مقفول.'
                : 'بيحاول يتصل تاني… لحد ما يرجع، الأرقام بتتحدّث لما تفتح الصفحات.';
        return IconButton(
          tooltip: t,
          onPressed: () => toast(context, t),
          icon: Container(width: 11, height: 11, decoration: BoxDecoration(color: c, shape: BoxShape.circle, boxShadow: [BoxShadow(color: c.withValues(alpha: .45), blurRadius: 6)])),
        );
      },
    );
  }
}
