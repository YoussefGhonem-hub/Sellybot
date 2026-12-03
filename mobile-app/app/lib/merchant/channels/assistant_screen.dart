// /m/assistant «المساعد» (POST api/store.ashx, StoreHandler in AccountHandlers.cs: only the fields sent change), the web's
// data-panel="settings" «إعدادات المساعد»: the store's name, the assistant's name, the welcome, up to 4 suggested questions with
// «✨ اقترحلي من داتا المتجر» (knowledge.ashx?action=suggest: Claude writes them, nothing is saved until «حفظ الإعدادات»), the
// instructions. The answer is "me" again (Me.Describe).
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'common.dart';

class MAssistantScreen extends StatefulWidget {
  const MAssistantScreen({super.key});
  @override
  State<MAssistantScreen> createState() => _MAssistantScreenState();
}

class _MAssistantScreenState extends State<MAssistantScreen> {
  final name = TextEditingController(), bot = TextEditingController(), welcome = TextEditingController(), ins = TextEditingController();
  final sugg = List.generate(4, (_) => TextEditingController());
  String msg = '';
  bool msgOk = false;
  bool _dirtyNow = false;   // changes not saved: going back asks first (askLeave)

  @override
  void initState() {
    super.initState();
    _fill(Me.I.value);
    for (final c in [name, bot, welcome, ins, ...sugg]) {
      c.addListener(_watch);
    }
  }

  bool get _dirty {
    final me = Me.I.value;
    final list = me.s('suggestions').split('\n').where((x) => x.trim().isNotEmpty).toList();
    return name.text != me.s('name') || bot.text != me.s('botName') || welcome.text != me.s('welcome') || ins.text != me.s('instructions') ||
        List.generate(4, (i) => sugg[i].text.trim() != (i < list.length ? list[i].trim() : '')).any((x) => x);
  }

  void _watch() {
    final d = _dirty;
    if (d != _dirtyNow && mounted) setState(() => _dirtyNow = d);
  }

  void _fill(Json me) {
    name.text = me.s('name');
    bot.text = me.s('botName');
    welcome.text = me.s('welcome');
    ins.text = me.s('instructions');
    final list = me.s('suggestions').split('\n').where((x) => x.trim().isNotEmpty).toList();
    for (var i = 0; i < 4; i++) {
      sugg[i].text = i < list.length ? list[i] : '';
    }
  }

  @override
  void dispose() {
    for (final c in [name, bot, welcome, ins, ...sugg]) {
      c.dispose();
    }
    super.dispose();
  }

  void _say(String t, [bool ok = false]) => setState(() {
        msg = t;
        msgOk = ok;
      });

  Future<bool> _save() async {
    _say('');
    try {
      final r = asJson(await Api.I.post('store.ashx', {
        'name': name.text,
        'botName': bot.text,
        'welcome': welcome.text,
        'instructions': ins.text,
        'suggestions': sugg.map((c) => c.text.trim()).where((x) => x.isNotEmpty).join('\n'),
      }));
      if (r.has('slug')) {
        Me.I.set(r);
      } else {
        await Me.I.reload();
      }
      if (!mounted) return true;
      _fill(Me.I.value);
      _say('اتحفظ ✅', true);
      return true;
    } catch (e) {
      if (mounted) _say(errText(e));
      return false;
    }
  }

  Future<void> _suggest() async {
    _say('');
    try {
      final d = asJson(await Api.I.post('knowledge.ashx', <String, dynamic>{}, q: {'action': 'suggest'}));
      if (!mounted) return;
      final list = d.ss('suggestions');
      setState(() {
        for (var i = 0; i < 4; i++) {
          sugg[i].text = i < list.length ? list[i] : '';
        }
      });
      _say('✨ دي أسئلة من داتا متجرك. عدّل فيها براحتك، وبعدين دوس "حفظ الإعدادات".', true);
    } catch (e) {
      if (mounted) _say(errText(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return PopScope(
      canPop: !_dirtyNow,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        final r = await askLeave(context, 'تعديلاتك في «المساعد» لسه ماتحفظتش. لو خرجت من غير حفظ هتضيع.');
        if (r == null || !context.mounted) return;
        if (r && !await _save()) return;
        if (!r) _fill(Me.I.value);
        if (context.mounted) Navigator.of(context).pop();
      },
      child: SbPage(
      title: 'المساعد',
      body: Items([
        Text('اسمه وطريقة كلامه وأول رسالة الزبون بيشوفها', style: TextStyle(color: s.muted)),
        Field(name, 'اسم المتجر', maxLength: 100),
        Field(bot, 'اسم المساعد', hint: 'اختياري، مثلًا: سارة', maxLength: 50, helper: 'سيبه فاضي والمساعد هيتكلم باسم المتجر بس. ولو كتبت اسم، هيعرّف نفسه بيه.'),
        Field(welcome, 'رسالة الترحيب', multiline: true, maxLength: 600, helper: 'أول رسالة الزبون بيشوفها لما يفتح الشات على موقعك أو لينك الشات (مش بتتبعت على الواتساب والماسنجر). ينفع تستخدم **كلام بخط عريض**.'),
        Section(
          title: 'أسئلة مقترحة للزبون',
          sub: 'بتظهر للزبون كأزرار تحت أول رسالة في الشات على موقعك ولينك الشات، يدوس عليها بدل ما يكتب. سيبها فاضية عشان ماتظهرش.',
          children: [
            for (var i = 0; i < 4; i++) Field(sugg[i], 'سؤال ${fmt(i + 1)}', hint: i == 0 ? 'مثلًا: التوصيل لإسكندرية بكام؟ 🚚' : i == 1 ? 'المقاس L متاح؟ 📏' : null, maxLength: 100),
            Align(alignment: AlignmentDirectional.centerStart, child: BusyButton('✨ اقترحلي من داتا المتجر', ghost: true, onPressed: _suggest)),
          ],
        ),
        Field(ins, 'تعليمات إضافية للمساعد',
            multiline: true,
            maxLength: 20000,
            hint: 'مثال: ردودك قصيرة وبالمصري، ورشّح المنتج الأغلى لو الزبون محتار، وماتديش خصم من عندك.',
            helper: 'أسلوب الكلام، قواعد مهمة، حاجات مايقولهاش... (الداتا نفسها في "داتا المتجر").'),
        if (msg.isNotEmpty) Msg(msg, ok: msgOk),
        BusyButton('حفظ الإعدادات', expand: true, onPressed: _save),
        CardBox(
          onTap: () => goTo(context, '/m/chat-look'),
          child: Row(children: [
            const Text('🎨', style: TextStyle(fontSize: 20)),
            const SizedBox(width: 10),
            const Expanded(child: Text('شكل الشات: الفقاعة والألوان واللوجو', style: TextStyle(fontWeight: FontWeight.w600))),
            Icon(Icons.chevron_left_rounded, color: s.muted),
          ]),
        ),
      ]),
    ));
  }
}
