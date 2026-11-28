// Phase 12: «⏱️ الشغل التلقائي», GET superadmin.ashx?action=jobs (Jobs.Stats), the card of admin.html's settings page:
// the state pill (jbPill), the last run, the runs in 24 hours by source, the longest stops (24 hours, 7 days),
// «الموقع بيصحّي نفسه», the home page's warning line (jbWarn), and «حدّث».
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

// nothing for 20 minutes = it has stopped (the web's jbStopped)
bool jobsStopped(Json j) => !j.has('lastMin') || j.n('lastMin') > 20;

/// the web's jbPill: «شغال في ميعاده ✓» / «شغال، بس وقف شوية» / «واقف من …» / «لسه ماشتغلش»
class JobsPill extends StatelessWidget {
  final Json j;
  const JobsPill(this.j, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final stop = jobsStopped(j), slow = j.n('gap24') >= 20;
    final text = !j.has('last') ? 'لسه ماشتغلش' : stop ? 'واقف من ${minutesAr(j.n('lastMin'))}' : slow ? 'شغال، بس وقف شوية' : 'شغال في ميعاده ✓';
    return Pill(text, color: stop ? s.err : slow ? s.warn : s.ok);
  }
}

class JobsScreen extends StatefulWidget {
  const JobsScreen({super.key});
  @override
  State<JobsScreen> createState() => _JobsScreenState();
}

class _JobsScreenState extends State<JobsScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  static const _src = {'timer': 'من جوه الموقع', 'health': 'UptimeRobot', 'cron': 'GitHub', 'now': 'عرض بدأ أو منتج رجع'};

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'الشغل التلقائي',
      actions: [TextButton(onPressed: () => key.currentState?.reload(), child: const Text('حدّث'))],
      body: LoadView<Json>(
        key: key,
        load: () => Api.I.sa('jobs'),
        builder: (context, j, reload) => Items([
          ..._warn(context, j),
          _card(context, j),
          BusyButton('حدّث', ghost: true, expand: true, icon: Icons.refresh_rounded, onPressed: reload),
        ]),
      ),
    );
  }

  // the web's jbWarn (the bar on the home page)
  List<Widget> _warn(BuildContext context, Json j) {
    final s = Sb.of(context);
    if (!j.has('last')) return const [];
    if (jobsStopped(j)) return [Note('الشغل التلقائي واقف من ${minutesAr(j.n('lastMin'))}. التذكيرات والتنبيهات والعروض مش بتتبعت.', color: s.err, icon: '⛔')];
    if (j.n('gap24') >= 60) return [Note('الشغل التلقائي وقف ${minutesAr(j.n('gap24'))} في آخر 24 ساعة (من ${weekdayTime(j.s('gap24At'))})، ودلوقتي شغال.', color: s.warn, icon: '⚠️')];
    return const [];
  }

  Widget _card(BuildContext context, Json j) {
    final s = Sb.of(context);
    final stop = jobsStopped(j), slow = j.n('gap24') >= 20;
    final every = j.n('every', 5);
    final rows = <Widget>[];
    if (!j.has('last')) {
      rows.add(const InfoRow('آخر مرة اشتغل', value: '—'));
    } else {
      final by = j.m('by');
      final bySrc = _src.keys.where((k) => by.i(k) > 0).map((k) => '${_src[k]} ${fmt(by.i(k))}').join(' · ');
      final since = parseIso(j.s('since'));
      final young = since != null && DateTime.now().difference(since) < const Duration(hours: 24);
      final lastMin = j.n('lastMin');
      rows.addAll([
        _Row('آخر مرة اشتغل', lastMin < 1 ? 'دلوقتي' : 'من ${minutesAr(lastMin)}', color: stop ? s.err : s.ok),
        _Row(young ? 'اشتغل كام مرة' : 'اشتغل كام مرة آخر 24 ساعة', fmt(j.i('runs24')),
            labelSmall: young ? 'بنسجّل من ${weekdayTime(j.s('since'))}' : null, small: bySrc.isEmpty ? null : bySrc),
        _Row('أطول وقفة آخر 24 ساعة', minutesAr(j.n('gap24')), small: j.n('gap24') >= 20 ? 'من ${weekdayTime(j.s('gap24At'))}' : null, color: slow ? s.err : s.ok),
        _Row('أطول وقفة آخر 7 أيام', minutesAr(j.n('gap7')), small: j.n('gap7') >= 20 ? 'من ${weekdayTime(j.s('gap7At'))}' : null),
        _Row('الموقع بيصحّي نفسه كل دقيقتين', j.s('ping') == 'ok' ? 'شغال ✓' : j.s('ping') == 'failed' ? 'مش بيوصل' : 'لسه بيبدأ', color: j.s('ping') == 'failed' ? s.err : null),
      ]);
    }
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          const Expanded(child: Text('⏱️ الشغل التلقائي', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16))),
          JobsPill(j),
        ]),
        const SizedBox(height: 6),
        Text('تذكيرات السلة، ومتابعة تأكيد الأوردرات، وتنبيه المرتجع، والعروض، والتقارير: بتشتغل لوحدها كل ${minutesAr(every)}، حتى لو محدش فاتح الموقع.',
            style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6)),
        const SizedBox(height: 8),
        for (var i = 0; i < rows.length; i++) ...[if (i > 0) Divider(height: 1, color: s.line), rows[i]],
      ]),
    );
  }
}

/// one line of the web's .calc rows: the label (and a small line under it), the value (and a small line under it)
class _Row extends StatelessWidget {
  final String label, value;
  final String? labelSmall, small;
  final Color? color;
  const _Row(this.label, this.value, {this.labelSmall, this.small, this.color});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 9),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Expanded(
          flex: 5,
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(label, style: TextStyle(color: s.muted, fontSize: 14)),
            if (labelSmall != null) Text(labelSmall!, style: TextStyle(color: s.muted, fontSize: 12)),
          ]),
        ),
        const SizedBox(width: 10),
        Expanded(
          flex: 5,
          child: Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
            Text(value, textAlign: TextAlign.end, style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5, color: color)),
            if (small != null) Text(small!, textAlign: TextAlign.end, style: TextStyle(color: s.muted, fontSize: 12)),
          ]),
        ),
      ]),
    );
  }
}
