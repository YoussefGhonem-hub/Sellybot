// «المساعد يسكت قد إيه لما ترد بنفسك» (QuietTime.cs; the web's #quietCard in «إعدادات المساعد»): after the owner or the team answers a
// customer by hand, the assistant leaves that chat for this long. A ready time saves with a tap; «مدة تانية» opens a box
// (POST api/store.ashx {quietMin}, minutes, 1..1440). me.quietMin is missing on an older site: the card hides.
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'common.dart';

/// this store's time now, in minutes
int quietNow() => Me.I.value.i('quietMin', 15);

/// 15 -> «ربع ساعة», 90 -> «ساعة ونص» (the same words as QuietTime.Words and the web's quietWords)
String quietWords(int n) {
  String count(int x, String one, String two, String few) => x == 1 ? one : x == 2 ? two : '${fmt(x)} ${x <= 10 ? few : one}';
  final h = n ~/ 60, m = n % 60;
  final mins = count(m, 'دقيقة', 'دقيقتين', 'دقايق');
  if (h == 0) return m == 15 ? 'ربع ساعة' : m == 30 ? 'نص ساعة' : mins;
  final t = count(h, 'ساعة', 'ساعتين', 'ساعات');
  return m == 0 ? t : t + (m == 15 ? ' وربع' : m == 30 ? ' ونص' : ' و$mins');
}

class QuietCard extends StatefulWidget {
  const QuietCard({super.key});
  @override
  State<QuietCard> createState() => _QuietCardState();
}

class _QuietCardState extends State<QuietCard> {
  static const ready = [5, 15, 30, 60, 120, 360, 720, 1440];
  final n = TextEditingController();
  bool other = false, hours = false, ok = false, busy = false;
  String msg = '';

  @override
  void initState() {
    super.initState();
    final now = quietNow();
    other = !ready.contains(now);
    hours = now % 60 == 0;
    n.text = '${hours ? now ~/ 60 : now}';
  }

  @override
  void dispose() {
    n.dispose();
    super.dispose();
  }

  Future<void> _set(int min) async {
    if (busy) return;
    setState(() {
      busy = true;
      msg = '';
    });
    try {
      final r = asJson(await Api.I.post('store.ashx', {'quietMin': min}));
      if (r.has('slug')) {
        Me.I.set(r);
      } else {
        await Me.I.reload();
      }
      if (!mounted) return;
      setState(() {
        other = !ready.contains(quietNow());
        ok = true;
        msg = 'اتحفظ ✅ لما ترد بنفسك، المساعد هيسكت ${quietWords(quietNow())}.';
      });
    } catch (e) {
      if (mounted) {
        setState(() {
          ok = false;
          msg = errText(e);
        });
      }
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> _own() async {
    final v = (int.tryParse(digits(n.text)) ?? 0) * (hours ? 60 : 1);
    if (v < 1 || v > 1440) {
      setState(() {
        ok = false;
        msg = 'اكتب مدة من دقيقة لـ 24 ساعة.';
      });
      return;
    }
    await _set(v);
  }

  @override
  Widget build(BuildContext context) {
    if (!Me.I.value.has('quietMin')) return const SizedBox.shrink();
    final s = Sb.of(context), now = quietNow();
    return Section(
      title: 'لما ترد بنفسك، المساعد يسكت قد إيه؟',
      sub: 'لو انت أو حد من فريقك رد على زبون، المساعد بيسيبلكم المحادثة دي المدة اللي تختارها. كل رد منكم بيبدأ المدة من الأول، وباقي المحادثات شغالة عادي.',
      children: [
        Seg<int>(
          values: const [...ready, 0],
          selected: other ? 0 : now,
          label: (v) => v == 0 ? (ready.contains(now) ? 'مدة تانية' : 'مدة تانية: ${quietWords(now)}') : quietWords(v),
          onPick: (v) => v == 0
              ? setState(() {
                  other = true;
                  msg = '';
                })
              : _set(v),
        ),
        if (other) ...[
          Row(children: [
            SizedBox(
              width: 110,
              child: TextField(
                controller: n,
                keyboardType: TextInputType.number,
                inputFormatters: [LengthLimitingTextInputFormatter(4)],
                decoration: const InputDecoration(labelText: 'المدة'),
                onSubmitted: (_) => _own(),
              ),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: Seg<bool>(values: const [false, true], selected: hours, label: (v) => v ? 'ساعة' : 'دقيقة', onPick: (v) => setState(() => hours = v)),
            ),
          ]),
          Align(alignment: AlignmentDirectional.centerStart, child: BusyButton('احفظ المدة', onPressed: _own)),
        ],
        if (msg.isNotEmpty) Msg(msg, ok: ok),
        Text(
            'على الواتساب والماسنجر والإنستجرام وتيليجرام وكومنتات الصفحة. لو الزبون كتب ومحدش منكم رد عليه، المساعد بيرد على رسالته لوحده أول ما المدة تخلص. عايزه يرد قبلها؟ دوس «خلّي المساعد يرد دلوقتي» في «محادثاتي».',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
      ],
    );
  }
}
