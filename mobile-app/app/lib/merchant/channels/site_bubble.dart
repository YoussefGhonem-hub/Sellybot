// The chat bubble a linked Zid store shows by itself (StoreBubble.cs), and the owner's switch: the web's #siteBubble card in «موقع تاني»
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'common.dart';

class SiteBubbleCard extends StatefulWidget {
  final bool code;   // «موقع تاني» has the line to paste under this card
  const SiteBubbleCard({super.key, this.code = true});
  @override
  State<SiteBubbleCard> createState() => _SiteBubbleCardState();
}

class _SiteBubbleCardState extends State<SiteBubbleCard> {
  bool busy = false;

  Future<void> _set(bool on) async {
    setState(() => busy = true);
    try {
      final r = asJson(await Api.I.post('store.ashx', {'siteBubble': on}));
      if (r.has('slug')) {
        Me.I.set(r);
      } else {
        await Me.I.reload();
      }
      if (mounted) toast(context, on ? 'الفقاعة هتظهر في متجرك خلال دقايق ✅' : 'الفقاعة هتختفي من متجرك خلال دقايق ✅');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) {
    final b = Me.I.value.m('siteBubble');
    if (b.s('name').isEmpty) return const SizedBox.shrink();   // no linked store, or an older site
    final on = b.b('on');
    return Panel(title: 'فقاعة الشات على متجرك في ${b.s('name')}', children: [
      SwitchRow(
        title: 'أظهر الفقاعة على متجري',
        sub: on
            ? 'بتظهر لوحدها من غير ما تحط أي كود، بالشكل واللون اللي اخترتهم.${widget.code ? ' الكود اللي تحت لموقع تاني غير متجرك ده.' : ''}'
            : 'مخفية دلوقتي. لما تشغّلها تظهر في متجرك خلال دقايق.',
        value: on,
        onChanged: busy ? null : _set,
      ),
    ]);
  }
}
