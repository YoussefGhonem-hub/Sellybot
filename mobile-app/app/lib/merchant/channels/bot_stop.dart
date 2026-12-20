// «وقّف ردود المساعد» (BotStop.cs; the web's #stopCard in «المساعد»): the assistant answers nobody on any channel for the time picked, or
// until the owner starts it again (POST api/store.ashx {botStop: {on, min}}; min 0 = until he says, -1 = 9 in the morning). Only the answers
// stop: the store, confirmations and the rest go on. me.botStop = null while it answers; missing on an older site: the card hides.
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';

/// stopped now (a time that is over counts as answering)
bool botStopped(Json me) {
  final b = me.m('botStop');
  if (b.isEmpty) return false;
  final t = parseIso(b.s('till'));
  return t == null || t.isAfter(DateTime.now());
}

String stopTill(Json me) {
  final iso = me.m('botStop').s('till');
  return iso.isEmpty ? 'لحد ما ترجّعه' : 'لحد ${clockTill(iso)}';
}

Future<void> setBotStop(BuildContext context, bool on, [int min = 0]) async {
  try {
    final r = asJson(await Api.I.post('store.ashx', {
      'botStop': {'on': on, 'min': min}
    }));
    r.has('slug') ? Me.I.set(r) : await Me.I.reload();
    if (context.mounted) toast(context, on ? 'المساعد وقف عن الرد ${stopTill(Me.I.value)}' : 'المساعد رجع يرد على الرسايل الجديدة');
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
  }
}

const _times = {60: 'ساعة', 180: '3 ساعات', -1: 'لحد 9 الصبح', 0: 'لحد ما أرجّعه'};

/// the home's «وقّف الرد»: how long, then stopped
Future<void> askBotStop(BuildContext context) async {
  final min = await pickFrom<int>(context, title: 'توقّف ردود المساعد قد إيه؟', items: _times.keys.toList(), label: (v) => _times[v]!);
  if (min != null && context.mounted) await setBotStop(context, true, min);
}

class BotStopCard extends StatelessWidget {
  const BotStopCard({super.key});
  @override
  Widget build(BuildContext context) => ValueListenableBuilder(
        valueListenable: Me.I,
        builder: (context, me, _) {
          if (!me.containsKey('botStop')) return const SizedBox.shrink();
          final s = Sb.of(context), on = botStopped(me);
          return Section(
            title: on ? 'المساعد واقف عن الرد ${stopTill(me)}' : 'وقّف ردود المساعد',
            sub: on
                ? 'الرسايل اللي بتوصل دلوقتي محدش بيرد عليها غيرك. لما يرجع، بيرد على الرسايل الجديدة بس.'
                : 'عايز ترد على زباينك بنفسك شوية؟ وقّفه للمدة اللي تختارها، وبيرجع لوحده لما تخلص.',
            children: [
              if (on)
                Align(alignment: AlignmentDirectional.centerStart, child: BusyButton('خلّي المساعد يرد تاني', onPressed: () => setBotStop(context, false)))
              else
                Wrap(spacing: 8, runSpacing: 8, children: [for (final t in _times.entries) BusyButton(t.value, ghost: true, onPressed: () => setBotStop(context, true, t.key))]),
              Text(
                  'بيقف على الواتساب والماسنجر والإنستجرام والكومنتات وتيليجرام وشات الموقع. رسايل الزباين بتفضل توصلك في «محادثاتي»، ومتجرك وتأكيد الأوردرات ورسايل الشحن والعروض شغالين عادي.',
                  style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
            ],
          );
        },
      );
}
