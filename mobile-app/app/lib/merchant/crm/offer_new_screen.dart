// «✍️ اكتب العرض» (the web's #bcNew card): /m/offers/new, and /m/offers/new?group=<g> from a group of «زبايني»
// (the group ticked and its ready first lines, the part in [ ] selected for the owner to finish).
//   POST offers.ashx?action=count {audiences}   how many the ticked ones make together (a number in two counts once)
//   POST ?action=test {text, image, phone}   «📤 جرّب على رقمي»
//   POST ?action=create {text, image, audiences}   «📣 ابعت العرض»; then /m/offers/<id> follows it
// The picture comes from the gallery, made smaller on the phone to 1600 px (JPEG), and goes as a data URL like the web's.
// What can't be sent to right now is switched off, like the web: WhatsApp without its service/number, Telegram without a bot.
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'offers_common.dart';

class OfferNewScreen extends StatefulWidget {
  final String group;
  final List<String> keys;   // «📣 ابعتلهم رسالة» from «زبايني»: the ticked customers
  const OfferNewScreen({super.key, this.group = '', this.keys = const []});
  @override
  State<OfferNewScreen> createState() => _OfferNewScreenState();
}

const _main = [
  ('wa', 'كل اللي كلّموك على الواتساب'),
  ('wa30', 'اللي كلّموك على الواتساب آخر 30 يوم بس'),
  ('orders', 'اللي عملوا أوردرات'),
  ('restock', 'اللي طلبوا «بلّغني لما يرجع»'),
  ('list', 'قايمتك'),
  ('tg', '✈️ اللي كلّموا بوت التيليجرام بتاعك'),
  ('fb', '📘 اللي كلّموك على الماسنجر آخر 24 ساعة'),
];
const _groups = [
  ('c-lost', '😴 اشتروا واختفوا'),
  ('c-cart', '🛒 سابوا السلة'),
  ('c-look', '👀 اتفرجوا ومشتروش'),
  ('c-ask', '💬 سألوا وماشتروش'),
  ('c-fresh', '🌱 أول أوردر ليهم'),
  ('c-vip', '⭐ أحسن زباينك'),
  ('c-wait', '🔔 مستنيين منتج'),
];

class _OfferNewScreenState extends State<OfferNewScreen> {
  Json? bc;
  Object? error;
  final text = TextEditingController(), testPhone = TextEditingController();
  final focus = FocusNode();
  PickedImage? img;
  final aud = <String>{};
  ({int count, int wa, int tg, int fb, int fbOut, int waOut})? counted;
  Timer? countT;
  int countSeq = 0;
  String msg = '';
  bool good = false, sending = false, testing = false;

  @override
  void initState() {
    super.initState();
    text.addListener(() => setState(() {}));
    _load();
  }

  @override
  void dispose() {
    countT?.cancel();
    text.dispose();
    testPhone.dispose();
    focus.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final r = await loadOffers();
      if (!mounted) return;
      final first = bc == null;
      bc = r;
      if (first) _preset(r);
      setState(() {
        error = null;
        _fit();
      });
      _count();
    } catch (e) {
      if (!mounted) return;
      if (bc == null) {
        setState(() => error = e);
      } else {
        toast(context, errText(e), error: true);
      }
    }
  }

  // «ابعتلهم عرض» from a group: that group ticked, its first lines in the box, the [ ] part selected
  void _preset(Json r) {
    if (testPhone.text.isEmpty && r.s('ownerPhone').isNotEmpty) testPhone.text = localPhone(r.s('ownerPhone'));
    if (widget.keys.isNotEmpty) {
      aud
        ..clear()
        ..add('sel');
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) focus.requestFocus();
      });
      return;
    }
    final g = crGroups[crGroupKey(widget.group)];
    if (g == null || widget.group == 'back' || !Me.I.can('crmgroups')) return;
    aud
      ..clear()
      ..add('c-${widget.group}');
    text.text = g.m;
    final at = g.m.indexOf('['), to = g.m.indexOf(']');
    if (at >= 0 && to > at) text.selection = TextSelection(baseOffset: at, extentOffset: to + 1);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) focus.requestFocus();
    });
  }

  bool _off(String k) => k == 'tg' ? !bc!.b('telegram') : k == 'fb' ? !bc!.b('messenger') : k == 'sel' ? widget.keys.isEmpty : !bcWaOk(bc!);
  List<String> get _keys => aud.contains('sel') ? widget.keys : const [];

  /// what can't be sent to is switched off; «كل اللي كلّموك» already has the last 30 days
  void _fit() {
    aud.removeWhere(_off);
    if (!Me.I.can('crmgroups')) aud.removeWhere((k) => k.startsWith('c-'));
    if (aud.contains('wa')) aud.remove('wa30');
  }

  void _tick(String k, bool on) {
    setState(() {
      on ? aud.add(k) : aud.remove(k);
      _fit();
    });
    _count();
  }

  void _count() {
    countT?.cancel();
    if (aud.isEmpty) {
      setState(() => counted = null);
      return;
    }
    final my = ++countSeq;
    final list = aud.toList();
    countT = Timer(const Duration(milliseconds: 250), () async {
      try {
        final r = asJson(await Api.I.post('offers.ashx', {'audiences': list, 'keys': _keys}, q: {'action': 'count'}));
        if (!mounted || my != countSeq) return;
        setState(() => counted = (count: r.i('count'), wa: r.i('wa'), tg: r.i('tg'), fb: r.i('fb'), fbOut: r.i('fbOut'), waOut: r.i('waOut')));
      } catch (_) {
        if (mounted && my == countSeq) setState(() => counted = null);
      }
    });
  }

  void _name() {
    final v = text.value;
    final sel = v.selection;
    final a = sel.isValid ? sel.start : v.text.length, b = sel.isValid ? sel.end : v.text.length;
    final t = v.text.replaceRange(a, b, '{الاسم}');
    text.value = TextEditingValue(text: t, selection: TextSelection.collapsed(offset: a + 7));
    focus.requestFocus();
  }

  Future<void> _pick() async {
    try {
      var p = await pickImage(context, camera: false, maxSide: 1600, quality: 85);
      if (p == null) return;
      if (p.bytes.length > 1400 * 1024) p = await resizeImage(p.bytes, maxSide: 1600, quality: 70);
      if (!mounted) return;
      setState(() {
        img = p;
        msg = '';
      });
    } catch (_) {
      if (mounted) _say('مقدرناش نفتح الصورة دي، جرّب صورة تانية.', false);
    }
  }

  void _say(String t, bool ok) => setState(() {
        msg = t;
        good = ok;
      });

  Future<void> _test() async {
    final t = text.text.trim();
    if (t.isEmpty) {
      _say('اكتب رسالة العرض الأول.', false);
      focus.requestFocus();
      return;
    }
    setState(() {
      testing = true;
      msg = '';
    });
    try {
      final r = asJson(await Api.I.post('offers.ashx', {'text': t, 'image': img?.dataUrl, 'phone': testPhone.text.trim()}, q: {'action': 'test'}));
      if (mounted) _say('✅ اتبعتت على +${r.s('phone')}. بص على الواتساب.', true);
    } catch (e) {
      if (mounted) _say(errText(e), false);
    } finally {
      if (mounted) setState(() => testing = false);
    }
  }

  Future<void> _send() async {
    final t = text.text.trim();
    if (t.isEmpty) {
      _say('اكتب رسالة العرض الأول.', false);
      focus.requestFocus();
      return;
    }
    if (RegExp(r'\[اكتب[^\]]*\]').hasMatch(t)) {
      _say('كمّل الجزء اللي بين القوسين [ ] في رسالتك، أو امسحه.', false);
      focus.requestFocus();
      return;
    }
    if (aud.isEmpty) {
      _say('اختار العرض يروح لمين.', false);
      return;
    }
    final sp = counted ?? (count: 0, wa: 0, tg: 0, fb: 0, fbOut: 0, waOut: 0);
    final say = [
      if (sp.wa > 0) 'على الواتساب من رقم متجرك لـ ${numsN(sp.wa)}، ${bcEta(bc!, sp.wa)}',
      if (sp.tg > 0) 'على التيليجرام من بوت متجرك لـ ${peopleN(sp.tg)}',
      if (sp.fb > 0) 'على الماسنجر من صفحتك لـ ${peopleN(sp.fb)}',
    ];
    final ok = await confirm(context, title: 'تبعت العرض؟', body: 'هيتبعت ${say.join('\nو')}.\nرسالة رسالة، ومش بالليل، وتقدر توقّفه في أي وقت.', ok: 'ابعته', cancel: 'لسه');
    if (!ok || !mounted) return;
    setState(() {
      sending = true;
      msg = '';
    });
    try {
      final r = asJson(await Api.I.post('offers.ashx', {'text': t, 'image': img?.dataUrl, 'audiences': aud.toList(), 'keys': _keys}, q: {'action': 'create'}));
      if (_keys.isNotEmpty) bcSelSent = true;
      if (!mounted) return;
      toast(context, 'العرض بدأ يتبعت ✅');
      final id = r.m('current').i('id');
      if (id > 0) {
        context.pushReplacement('/m/offers/$id');
      } else {
        context.pop();
      }
    } catch (e) {
      if (mounted) _say(errText(e), false);
    } finally {
      if (mounted) setState(() => sending = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    if (!Me.I.can('broadcast')) return const PlanLocked(title: '✍️ اكتب العرض', what: 'ابعت عرض');
    final x = bc;
    return SbPage(
      title: '✍️ اكتب العرض',
      body: x == null
          ? (error == null
              ? const Center(child: CircularProgressIndicator())
              : ErrorState(
                  message: errText(error!),
                  onRetry: () {
                    setState(() => error = null);
                    _load();
                  }))
          : _page(context, x),
    );
  }

  Widget _page(BuildContext context, Json bc) {
    final s = Sb.of(context);
    final cur = bc.mOrNull('current');
    final need = bcNeed(bc);
    final waOk = bcWaOk(bc);
    final au = bc.m('audiences');
    final l = bc.m('limits');
    String sub(String k) {
      if (k == 'tg') return !bc.b('telegram') ? 'اربط بوت التيليجرام الأول من صفحة «تيليجرام»' : au.i('tg') > 0 ? peopleN(au.i('tg')) : 'لسه محدش كلّم البوت';
      if (k == 'fb') {
        final all = bc.i('fbAll'), n = au.i('fb');
        return !bc.b('messenger') ? 'اربط صفحة الفيسبوك الأول من «مسنجر وإنستجرام»'
            : n > 0 ? '${peopleN(n)}${all > n ? ' من ${fmt(all)} كلّموك على الماسنجر' : ''}'
            : all > 0 ? 'محدش كتبلك آخر 24 ساعة (عندك ${fmt(all)} على الماسنجر، العرض يوصلهم لما يكتبولك تاني)' : 'لسه محدش كلّمك على الماسنجر';
      }
      if (k == 'sel') return custN(widget.keys.length);
      return au.i(k) > 0 ? numsN(au.i(k)) : 'لسه مفيش أرقام';
    }

    Widget box(String k, String title) {
      final off = _off(k) || (k == 'wa30' && aud.contains('wa'));
      return CheckRow(title: title, sub: sub(k), value: aud.contains(k), onChanged: off ? null : (v) => _tick(k, v));
    }

    final body = bcCompose(text.text, text.text.contains('{الاسم}') ? 'أحمد' : '');
    final c = counted;
    String? total;
    if (c != null) {
      final parts = [
        if (c.wa > 0) '${numsN(c.wa)} على الواتساب، ${bcEta(bc, c.wa)}',
        if (c.tg > 0) '${peopleN(c.tg)} على التيليجرام، ${c.tg > 120 ? 'في دقايق' : 'في دقيقة أو اتنين'}',
        if (c.fb > 0) '${peopleN(c.fb)} على الماسنجر، ${c.fb > 120 ? 'في دقايق' : 'في دقيقة أو اتنين'}',
      ];
      // the ticked ones from «زبايني»: who it can't reach, and why
      final outs = [
        if (c.fbOut > 0) '${peopleN(c.fbOut)} على الماسنجر عدّى 24 ساعة على آخر رسالة منهم (فيسبوك مش بيسمح)',
        if (c.waOut > 0) '${numsN(c.waOut)} بعتوا «وقف» أو رقمهم مش صح',
      ];
      total = c.count > 0
          ? '📊 العرض هيروح لـ ${parts.join('، و')}.${c.count > l.i('maxOffer', 20000) ? '\n⚠️ ده أكتر من الحد للعرض الواحد، اختار مجموعة أصغر.' : ''}'
          : 'مفيش حد في اللي اخترته لسه.';
      if (outs.isNotEmpty) total += '\nℹ️ مش هيوصل لـ ${outs.join('، ولـ ')}.';
    }
    final optouts = bc.i('optouts');
    final safe = [
      '• الرسايل مش بتتبعت لكله مرة واحدة: ${bcPace(l)}، والوقت بيتغيّر كل مرة.',
      '• ${fmt(l.i('daily', 100))} رسالة في اليوم بالكتير${l.i('dailyMax') > l.i('daily', 100) ? ' دلوقتي عشان رقمك لسه مربوط جديد، وبتزيد كل يوم لحد ${fmt(l.i('dailyMax'))}' : ''}، والباقي بيكمّل لوحده تاني يوم. ومش بنبعت بالليل (من ${fmt(11)} بالليل لـ ${fmt(9)} الصبح).',
      '• اللي كلّموك قريب بيوصلهم الأول، والأرقام اللي ضفتها في قايمتك في الآخر.',
      '• العرض بيقف لوحده لو ناس كتير بعتت «وقف» أو أرقام كتير ماوصلتهاش، ويوصلك إشعار، وإنت اللي بتقرر يكمّل ولا لأ.',
      '• كل رسالة في آخرها «ابعت وقف»، واللي يبعتها مايوصلهوش أي عرض تاني منك${optouts > 0 ? ' (لحد دلوقتي ${numsN(optouts)})' : ''}.',
      '• ابعت لزباين عارفينك بس. الرسايل لناس ماتعرفكش هي أكتر حاجة بتخلي واتساب يقفل الرقم، لأنهم بيعملوا بلاغ (Report).',
      '• لما الزبون يرد على العرض، المساعد بيرد عليه وهو عارف العرض، زي أي محادثة.',
      if (bc.b('messenger'))
        '• على الماسنجر العرض بيتبعت من صفحتك، وبس للي كتبولك في آخر 24 ساعة: ده شرط فيسبوك، واللي عدّى عليه أكتر مبيوصلوش لحد ما يكتبلك تاني.',
      if (bc.b('telegram'))
        '• على التيليجرام العرض بيتبعت من بوت متجرك مش من رقمك، فبيوصل أسرع (رسالة كل ثانية تقريبًا) ومن غير حد يومي، ولكل اللي كلّموا البوت أو داسوا Start. وبرضه فيه «وقف».',
    ];
    return Items([
      if (need != null) NeedBar(bc),
      if (cur != null)
        Note('⏳ فيه عرض لسه ماخلصش. استنى لما يخلص، أو ألغي الباقي منه الأول.',
            color: s.warn, action: TextButton(onPressed: () => context.pushReplacement('/m/offers/${cur.i('id')}'), child: const Text('تابعه'))),
      // the message
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const Text('✍️ اكتب العرض', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
          const SizedBox(height: 10),
          TextField(
            controller: text,
            focusNode: focus,
            minLines: 5,
            maxLines: 12,
            maxLength: l.i('maxText', 900),
            keyboardType: TextInputType.multiline,
            decoration: const InputDecoration(hintText: 'أهلًا {الاسم} 👋\nعندنا خصم 20% على كل الكوتشيات لحد يوم الجمعة 🔥\nاطلب من هنا: …'),
            buildCounter: (context, {required currentLength, required isFocused, maxLength}) =>
                Text('${fmt(currentLength)} / ${fmt(maxLength ?? 900)}', style: TextStyle(color: s.muted, fontSize: 12)),
          ),
          Wrap(spacing: 8, runSpacing: 8, children: [
            OutlinedButton(onPressed: _name, child: const Text('👤 + اسم الزبون')),
            OutlinedButton(onPressed: _pick, child: Text(img == null ? '🖼️ ضيف صورة' : '🖼️ غيّر الصورة')),
          ]),
          if (img != null) ...[
            const SizedBox(height: 10),
            Align(
              alignment: AlignmentDirectional.centerStart,
              child: Stack(children: [
                ClipRRect(borderRadius: BorderRadius.circular(12), child: Image.memory(img!.bytes, height: 120, fit: BoxFit.cover)),
                PositionedDirectional(
                  top: 4,
                  end: 4,
                  child: Material(
                    color: Colors.black54,
                    shape: const CircleBorder(),
                    child: IconButton(
                      tooltip: 'شيل الصورة',
                      visualDensity: VisualDensity.compact,
                      onPressed: () => setState(() => img = null),
                      icon: const Icon(Icons.close_rounded, color: Colors.white, size: 18),
                    ),
                  ),
                ),
              ]),
            ),
          ],
          const SizedBox(height: 8),
          Text('«اسم الزبون» بيتكتب مكانه الاسم الأول لو عارفينه (من أوردراته أو من قايمتك)، ولو مش عارفينه بيتشال لوحده.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
        ]),
      ),
      // who it goes to
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const Text('👥 العرض يروح لمين؟', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
          const SizedBox(height: 4),
          if (widget.keys.isNotEmpty) box('sel', '☑️ اللي حددتهم في «زبايني»'),
          for (final a in _main) box(a.$1, a.$2),
          if (Me.I.can('crmgroups')) ...[
            Padding(padding: const EdgeInsets.only(top: 8, bottom: 2), child: Text('🎯 مجموعات من «زبايني»', style: TextStyle(fontWeight: FontWeight.w700, color: s.brand))),
            for (final a in _groups) box(a.$1, a.$2),
            if (widget.group.startsWith('look:')) box('c-${widget.group}', '👀 ${bcAudName('c-${widget.group}')}'),
          ],
          if (!waOk && (bc.b('telegram') || bc.b('messenger'))) ...[
            const SizedBox(height: 6),
            Note('ℹ️ واتساب المتجر مش مربوط${bc.b('service') ? '' : ' أو خدمته مش مفعّلة'}، فالعرض هيروح على ${[if (bc.b('telegram')) 'التيليجرام', if (bc.b('messenger')) 'الماسنجر'].join(' و')} بس دلوقتي.', color: s.info),
          ],
          if (total != null) ...[const SizedBox(height: 8), Note(crAr(total), color: s.brand)],
        ]),
      ),
      // how it reaches the customer
      Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('👀 هتوصل للزبون كده', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
        const SizedBox(height: 8),
        Container(
          padding: const EdgeInsets.all(14),
          decoration: BoxDecoration(color: const Color(0xFFE5DDD5), borderRadius: BorderRadius.circular(16)),
          child: Align(
            alignment: AlignmentDirectional.centerEnd,
            child: ConstrainedBox(
              constraints: BoxConstraints(maxWidth: MediaQuery.sizeOf(context).width * .78),
              child: Container(
                padding: const EdgeInsets.all(8),
                decoration: BoxDecoration(color: const Color(0xFFDCF8C6), borderRadius: BorderRadius.circular(10)),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  if (img != null) Padding(padding: const EdgeInsets.only(bottom: 6), child: ClipRRect(borderRadius: BorderRadius.circular(8), child: Image.memory(img!.bytes))),
                  Text.rich(
                    TextSpan(children: [
                      if (body.isNotEmpty) ...bcFormat(body) else const TextSpan(text: 'اكتب رسالة العرض فوق…', style: TextStyle(color: Color(0xFF6B7C85))),
                      const TextSpan(text: '\n\nولو رسايلنا مش مناسبة، كلمة «وقف» هنا بتوقفها.', style: TextStyle(color: Color(0xFF6B7C85))),
                    ]),
                    style: const TextStyle(color: Color(0xFF111B21), height: 1.5, fontSize: 14.5),
                  ),
                  const Align(alignment: AlignmentDirectional.centerEnd, child: Text('✓✓', style: TextStyle(color: Color(0xFF53BDEB), fontSize: 11))),
                ]),
              ),
            ),
          ),
        ),
      ]),
      // the test
      if (waOk)
        CardBox(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Row(children: [
              Expanded(
                child: TextField(
                  controller: testPhone,
                  keyboardType: TextInputType.phone,
                  textDirection: TextDirection.ltr,
                  maxLength: 25,
                  decoration: const InputDecoration(labelText: 'رقمك للتجربة', hintText: '01001234567', counterText: ''),
                ),
              ),
              const SizedBox(width: 8),
              OutlinedButton(onPressed: need != null || testing ? null : _test, child: Text(testing ? '⏳ …' : '📤 جرّب على رقمي')),
            ]),
            const SizedBox(height: 6),
            Text('الرسالة بتوصلك دلوقتي على الرقم ده من رقم متجرك، عشان تشوف شكلها قبل ما تبعتها للكل.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
          ]),
        ),
      if (msg.isNotEmpty) Note(crAr(msg), color: good ? s.ok : s.err),
      FilledButton(
        onPressed: cur != null || need != null || sending ? null : _send,
        style: FilledButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 15)),
        child: Text(sending ? '⏳ …' : cur != null ? '⏳ فيه عرض لسه ماخلصش' : '📣 ابعت العرض', style: const TextStyle(fontSize: 16)),
      ),
      Expand(
        title: '🛡️ إزاي بنحافظ على رقمك من الحظر؟',
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          for (final t in safe) Padding(padding: const EdgeInsets.only(bottom: 6), child: Text(crAr(t), style: const TextStyle(height: 1.6))),
        ]),
      ),
    ]);
  }
}
