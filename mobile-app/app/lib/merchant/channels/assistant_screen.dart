// /m/assistant «المساعد» (POST api/store.ashx, StoreHandler in AccountHandlers.cs: only the fields sent change), the web's
// data-panel="settings" «إعدادات المساعد»: the store's name, the assistant's name, the welcome, up to 4 suggested questions with
// «✨ اقترحلي من معلوماتك» (knowledge.ashx?action=suggest: Claude writes them, nothing is saved until «حفظ الإعدادات»), the
// instructions. The answer is "me" again (Me.Describe).
// «🔗 لينك الشات بتاعك» (the CRO review, 2026-12-05; SlugChange.cs): the id in the chat link, made from the name at sign-up (store-1234
// for an Arabic name), changes with its own button ({slug} alone); the old link, the code on a website and the webhooks keep working.
// Not offered to the platform's own stores (me.slugFixed). The web's twin is #slugCard in «إعدادات المساعد».
// Tabs like the web's #setTabs (the user, 2026-12-27): «الاسم والترحيب» · «أسئلة الزبون» · «التعليمات» (the three save together with
// «حفظ الإعدادات») · «إيقاف الردود» (BotStopCard + QuietCard) · «لينك الشات» (when it can change); /m/assistant?tab=<key>.
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart';
import 'bot_stop.dart';
import 'quiet_time.dart';

class _SlugFormatter extends TextInputFormatter {
  @override
  TextEditingValue formatEditUpdate(TextEditingValue oldValue, TextEditingValue newValue) {
    final t = newValue.text.toLowerCase().replaceAll(RegExp(r'[^a-z0-9-]'), '');
    if (t == newValue.text) return newValue;
    return TextEditingValue(text: t, selection: TextSelection.collapsed(offset: t.length));
  }
}

class MAssistantScreen extends StatefulWidget {
  final String? tab;   // who · sugg · ins · stop · link (the web's #settings/<tab>)
  const MAssistantScreen({super.key, this.tab});
  @override
  State<MAssistantScreen> createState() => _MAssistantScreenState();
}

class _MAssistantScreenState extends State<MAssistantScreen> {
  final name = TextEditingController(), bot = TextEditingController(), welcome = TextEditingController(), ins = TextEditingController();
  final sugg = List.generate(4, (_) => TextEditingController());
  final slug = TextEditingController();
  String msg = '', slugMsg = '';
  bool msgOk = false, slugOk = false;
  bool _dirtyNow = false;   // changes not saved: going back asks first (askLeave)

  @override
  void initState() {
    super.initState();
    _fill(Me.I.value);
    for (final c in [name, bot, welcome, ins, ...sugg]) {
      c.addListener(_watch);
    }
    slug.text = Me.I.slug;
    slug.addListener(() {
      if (mounted) setState(() {});   // the whole link under the box
    });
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
    for (final c in [name, bot, welcome, ins, ...sugg, slug]) {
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

  void _saySlug(String t, [bool ok = false]) => setState(() {
        slugMsg = t;
        slugOk = ok;
      });

  Future<void> _changeSlug() async {
    final v = slug.text.trim().toLowerCase(), old = Me.I.slug;
    _saySlug('');
    if (v == old) {
      _saySlug('ده نفس لينكك دلوقتي. اكتب الجديد مكانه وبعدين دوس «غيّر اللينك».', true);
      return;
    }
    if (!RegExp(r'^[a-z0-9][a-z0-9-]{1,28}[a-z0-9]$').hasMatch(v)) {
      _saySlug('اللينك لازم يكون من 3 لـ 30 حرف: حروف إنجليزي صغيرة وأرقام وشرطة (-)، ويبدأ ويخلص بحرف أو رقم.');
      return;
    }
    try {
      final r = asJson(await Api.I.post('store.ashx', {'slug': v}));
      if (r.has('slug')) {
        Me.I.set(r);
      } else {
        await Me.I.reload();
      }
      if (!mounted) return;
      slug.text = Me.I.slug;
      _saySlug('✅ لينكك الجديد:\n${chatLink()}\nوالقديم ($old) لسه شغال ويفتح نفس الشات.', true);
    } catch (e) {
      if (mounted) _saySlug(errText(e));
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
      child: PfPage(
        title: 'المساعد',
        tab: widget.tab,
        onRefresh: () async {
          await Me.I.reload();
          if (mounted && !_dirty) setState(() => _fill(Me.I.value));
        },
        tabs: [
          ('who', 'الاسم والترحيب', (context) => [
                const PfLead('المساعد بيعرّف نفسه بإيه، وأول رسالة الزبون بيشوفها في الشات.'),
                Field(name, 'اسم المتجر', maxLength: 100),
                Field(bot, 'اسم المساعد', hint: 'اختياري، مثلًا: سارة', maxLength: 50, helper: 'سيبه فاضي والمساعد هيتكلم باسم المتجر بس. ولو كتبت اسم، هيعرّف نفسه بيه.'),
                Field(welcome, 'رسالة الترحيب', multiline: true, maxLength: 600, helper: 'أول رسالة الزبون بيشوفها لما يفتح الشات على موقعك أو لينك الشات (مش بتتبعت على الواتساب والماسنجر). ينفع تستخدم **كلام بخط عريض**.'),
                ..._saveRow(),
                CardBox(
                  onTap: () => goTo(context, '/m/chat-look'),
                  child: Row(children: [
                    Icon(Icons.palette_outlined, color: s.muted),
                    const SizedBox(width: 10),
                    const Expanded(child: Text('شكل الشات: الفقاعة والألوان واللوجو', style: TextStyle(fontWeight: FontWeight.w600))),
                    Icon(Icons.chevron_left_rounded, color: s.muted),
                  ]),
                ),
              ]),
          ('sugg', 'أسئلة الزبون', (context) => [
                const PfLead('لحد 4 أسئلة، بتظهر للزبون أزرار تحت أول رسالة في الشات: يدوس بدل ما يكتب. إجابة كل سؤال لازم تكون في «علّم مساعدك».'),
                for (var i = 0; i < 4; i++) Field(sugg[i], 'سؤال ${fmt(i + 1)}', hint: i == 0 ? 'مثلًا: التوصيل لإسكندرية بكام؟ 🚚' : i == 1 ? 'المقاس L متاح؟ 📏' : null, maxLength: 100),
                Align(alignment: AlignmentDirectional.centerStart, child: BusyButton('✨ اقترحلي من معلوماتك', ghost: true, onPressed: _suggest)),
                Text('مش عارف تكتب إيه؟ دوس «اقترحلي» ويكتبهالك من داتاك. وسيبها فاضية عشان ماتظهرش.', style: TextStyle(color: s.muted, fontSize: 13)),
                ..._saveRow(),
              ]),
          ('ins', 'التعليمات', (context) => [
                const PfLead('أسلوبه وقواعده: يتكلم إزاي، يعمل إيه، ومايقولش إيه. سطر لكل قاعدة، زي ما بتكلّم موظف جديد عندك.'),
                Field(ins,
                    'تعليمات إضافية للمساعد',
                    multiline: true,
                    maxLength: 20000,
                    hint: 'مثال: ردودك قصيرة وبالمصري، ورشّح المنتج الأغلى لو الزبون محتار، وماتديش خصم من عندك.',
                    helper: 'أسلوب الكلام، قواعد مهمة، حاجات مايقولهاش... (الداتا نفسها في "علّم مساعدك").'),
                ..._saveRow(),
              ]),
          ('stop', 'إيقاف الردود', (context) => const [BotStopCard(), QuietCard()]),
          if (!Me.I.value.b('slugFixed'))
            ('link', 'لينك الشات', (context) => [
                  Section(
                    title: 'لينك الشات بتاعك',
                    sub: 'ده اللينك اللي بتحطه في البايو وبتبعته لزباينك. خلّي آخره اسم متجرك بالإنجليزي عشان يبقى سهل يتحفظ.',
                    children: [
                      TextField(
                        controller: slug,
                        textDirection: TextDirection.ltr,
                        keyboardType: TextInputType.visiblePassword,
                        autocorrect: false,
                        enableSuggestions: false,
                        maxLength: 30,
                        inputFormatters: [_SlugFormatter()],
                        decoration: const InputDecoration(
                            labelText: 'آخر لينك الشات (بالإنجليزي)',
                            hintText: 'my-store',
                            helperText: 'حروف إنجليزي صغيرة وأرقام وشرطة (-)، من 3 لـ 30. اللينك القديم هيفضل شغال ويفتح نفس الشات.',
                            helperMaxLines: 3),
                      ),
                      Text('$siteBase?store=${slug.text.isEmpty ? '…' : slug.text}', textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 13)),
                      if (slugMsg.isNotEmpty) Msg(slugMsg, ok: slugOk),
                      Align(alignment: AlignmentDirectional.centerStart, child: BusyButton('غيّر اللينك', onPressed: _changeSlug)),
                    ],
                  ),
                ]),
        ],
      ),
    );
  }

  /// the message and «حفظ الإعدادات» under each of the form's three tabs (it saves all three)
  List<Widget> _saveRow() => [
        if (msg.isNotEmpty) Msg(msg, ok: msgOk),
        BusyButton('حفظ الإعدادات', expand: true, onPressed: _save),
      ];
}
