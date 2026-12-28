// /m/shop-seasons: «قوالب المواسم» (seasons.js): a ready look for a season on top of the store's, in the days the owner picks; it goes in
// the draft like any change (the preview shows it, «انشر» publishes it) and ends by itself after its last day.
//   GET ?a=sea → {today, list: [{k, ar, en, lunar, from, to}], tip, maxDays, offers: [{id, name, on}]}
//   the season is draft.season = {k, from, to, offer}, saved with POST {a:"look", look}; POST {a:"sea-seen", k} once it's picked
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'common.dart';
import 'home.dart' show seasonEmoji;

class SeasonsScreen extends StatefulWidget {
  const SeasonsScreen({super.key});
  @override
  State<SeasonsScreen> createState() => _SeasonsScreenState();
}

class _SeasonsScreenState extends State<SeasonsScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  Future<Json> load() async {
    await ShopState.I.load();
    return shopGet('sea');
  }

  int span(String a, String b) => DateTime.parse('${b}T12:00:00').difference(DateTime.parse('${a}T12:00:00')).inDays;
  String plus(String iso, int n) => isoDay(DateTime.parse('${iso}T12:00:00').add(Duration(days: n)));

  /// setSea(): the last day after the first, and not longer than the server keeps
  Future<void> setSea(Json data, Json? s) async {
    final max = data.i('maxDays', 75);
    if (s != null) {
      if (s.s('from').isEmpty || s.s('to').isEmpty || s.s('to').compareTo(s.s('from')) < 0) throw ApiError(400, 'days', 'آخر يوم لازم يكون بعد أول يوم.');
      if (span(s.s('from'), s.s('to')) >= max) throw ApiError(400, 'days', 'الموسم ماينفعش يكون أطول من ${fmt(max - 1)} يوم.');
    }
    final look = {...ShopState.I.draft, 'season': s};
    await shopPost('look', {'look': look});
    ShopState.I.setDraft(look);
    if (mounted) setState(() {});
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'قوالب المواسم',
        body: LoadView<Json>(key: key, load: load, builder: (context, data, reload) => Items(_items(context, data))),
      );

  List<Widget> _items(BuildContext context, Json data) {
    final s = Sb.of(context);
    final cur = ShopState.I.draft.mOrNull('season');
    final list = data.ls('list');
    final today = data.s('today');
    Widget choose() => Wrap(spacing: 8, runSpacing: 8, children: [
          for (final x in list)
            SizedBox(
              width: 158,
              child: CardBox(
                padding: const EdgeInsets.all(10),
                border: cur?.s('k') == x.s('k') ? s.brand : null,
                onTap: () async {
                  try {
                    await setSea(data, {'k': x.s('k'), 'from': x.s('from'), 'to': x.s('to'), 'offer': cur?.i('offer') ?? 0});
                    shopPost('sea-seen', {'k': x.s('k')}).catchError((Object _) => <String, dynamic>{});
                    if (context.mounted) toast(context, 'اتحط في المسودة ✅');
                  } catch (e) {
                    if (context.mounted) toast(context, errText(e), error: true);
                  }
                },
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(seasonEmoji(x.s('k')), style: const TextStyle(fontSize: 20)),
                  Text(x.s('ar'), style: const TextStyle(fontWeight: FontWeight.w700)),
                  if (x.s('from').isNotEmpty) Text('${x.b('lunar') ? 'متوقع ' : ''}${dayWords(x.s('from'))} لحد ${dayWords(x.s('to'))}', style: TextStyle(color: s.muted, fontSize: 12)),
                ]),
              ),
            ),
        ]);
    if (cur == null || cur.s('k').isEmpty) {
      return [
        const Hint('شكل جاهز للموسم فوق شكل متجرك: ألوان ماشية مع لونك، رسومات بسيطة، تهنئة في الشريط اللي فوق، وعنوان أول الصفحة لو مكتبتش عنوان. بيظهر في الأيام اللي تختارها بس، وبيختفي لوحده.'),
        const SubHead('اختار الموسم'),
        const Hint('الأيام بتتحط لوحدها، وتقدر تغيّرها بعد كده.'),
        choose(),
      ];
    }
    final m = list.where((x) => x.s('k') == cur.s('k')).firstOrNull ?? {'ar': cur.s('k')};
    final from = cur.s('from'), to = cur.s('to');
    final state = today.compareTo(to) > 0
        ? ('خلص يوم ${dayWords(to)}. غيّر الأيام لو عايزه تاني.', 'g')
        : today.compareTo(from) < 0
            ? ('هيبدأ يوم ${dayWords(from)}، بعد ما تنشر.', 'b')
            : ('شغال لحد ${dayWords(to)} (بعد ما تنشر).', 'ok');
    final offers = data.ls('offers');
    final max = data.i('maxDays', 75);
    Future<void> run(Future<void> Function() f) async {
      try {
        await f();
      } catch (e) {
        if (context.mounted) toast(context, errText(e), error: true);
      }
    }

    return [
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            Text(seasonEmoji(cur.s('k')), style: const TextStyle(fontSize: 26)),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text('شكل ${m.s('ar')}', style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
                const SizedBox(height: 4),
                Pill(state.$1, color: toneColor(context, state.$2)),
              ]),
            ),
            BusyButton('شيله', ghost: true, onPressed: () => setSea(data, null)),
          ]),
          const SizedBox(height: 12),
          Row(children: [
            Expanded(
              child: _day(context, 'أول يوم', from, (v) => run(() async {
                    // a new first day moves the whole season (same length)
                    await setSea(data, {...cur, 'from': v, 'to': plus(v, span(from, to).clamp(0, max - 1))});
                  })),
            ),
            const SizedBox(width: 10),
            Expanded(child: _day(context, 'آخر يوم', to, (v) => run(() => setSea(data, {...cur, 'to': v})))),
          ]),
          if (m.b('lunar')) const Padding(padding: EdgeInsets.only(top: 8), child: Hint('الأيام دي متوقعة من التقويم، والرؤية ممكن تقدّمها أو تأخّرها يوم. اتأكد منها قبل الموسم.')),
          const SizedBox(height: 12),
          Pick<int>(
            label: 'عرض معاه (اختياري)',
            value: cur.i('offer'),
            items: [(0, 'من غير عرض'), for (final o in offers) (o.i('id'), '${o.s('name')}${o.b('on') ? '' : ' (مش شغال دلوقتي)'}')],
            helper: 'منتجات العرض بتاخد علامة «${m.s('ar')}»، والشريط بيظهر فيه «شوف العروض» طول ما العرض شغال بس.',
            onChanged: (v) => run(() => setSea(data, {...cur, 'offer': v})),
          ),
          const SizedBox(height: 10),
          // «رأس السنة» has its own celebration (shop/season.js NY/FX), said as on the web (seasons.js)
          Hint('الشكل بيظهر للزباين بين اليومين دول بتوقيت مصر، وبيختفي لوحده بعد آخر يوم. ${cur.s('k') == 'newyear' ? 'ماشي مع أي قالب، وفيه احتفال: لمبات ملونة بتنوّر في الشريط، والسنة الجديدة بالدهبي، وعدّ تنازلي لحد نص الليل بساعة الزبون (مش لعرض)، وصواريخ بألوان متجرك أول ما الزبون يفتح المتجر وشرارة لما يضيف للسلة واحتفال لما يطلب. الساعة 12 الشريط بيقول «أهلًا يا» السنة الجديدة. الصواريخ مابتقفلش أي زرار، ومابتظهرش لو الحركة مقفولة في «الحركة» أو على موبايل الزبون.' : 'ماشي مع أي قالب، ومن غير عداد ولا وعود: العداد بيظهر بس لو عرضك نفسه عليه عداد.'}'),
        ]),
      ),
      const Hint('المسودة اتحفظت. افتح «معاينة خاصة» تشوفه، و«انشر» عشان الزباين يشوفوه.'),
      const SubHead('موسم تاني'),
      choose(),
    ];
  }

  Widget _day(BuildContext context, String label, String v, ValueChanged<String> onPick) => InkWell(
        onTap: () async {
          final d = await pickDay(context, v);
          if (d != null) onPick(d);
        },
        child: InputDecorator(decoration: InputDecoration(labelText: label, suffixIcon: const Icon(Icons.event_rounded)), child: Text(dayWords(v))),
      );
}
