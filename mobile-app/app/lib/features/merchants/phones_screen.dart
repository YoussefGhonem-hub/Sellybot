// «📱 أرقام التجار والرسايل» (admin-growth.js phones): every owner's WhatsApp number; filter, tick, write one message, and it goes
// out from Sellybot's own number at the offers' safe pace (batches: 5, a rest, 5…). «📞 وكمان كل اللي كلّمونا» adds everyone else
// who wrote to Sellybot's WhatsApp (send.contacts). GET merchants, POST merchants-send {ids, contacts, text},
// GET merchants-results&id= (every number of one message: 10 a page in the sheet), POST merchants-control {id, do: pause|resume|stop}.
// (2026-12-01, like the web) 10 merchants a page, and the plan with the services each one uses as icons (common.dart ServiceIcons).
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../shops/page_top.dart';
import '../wa/widgets.dart' show PageNav;
import 'common.dart';
import 'msg_ideas.dart';

class MerchantsPhonesScreen extends StatefulWidget {
  /// merchants ticked when it opens («✉️ رسالة» from «نشاط التجار»)
  final List<int> preset;
  /// a ready message put in the box when it opens (msg_ideas.dart ideaText: «rate» from «⭐ آراء التجار»)
  final String idea;
  const MerchantsPhonesScreen({super.key, this.preset = const [], this.idea = ''});
  @override
  State<MerchantsPhonesScreen> createState() => _MerchantsPhonesScreenState();
}

const _filters = ['all', 'trial', 'paid', 'expired', 'new7', 'idle3', 'never', 'shop', 'shoponly', 'optout'];
const _fLabel = {
  'all': 'الكل', 'trial': 'في التجربة', 'paid': 'مشترك', 'expired': 'خلص اشتراكه أو تجربته', 'new7': 'اتسجل آخر ٧ أيام',
  'idle3': 'مش داخل من ٣ أيام+', 'never': 'اتسجل ومارجعش', 'shop': '🏗️ بدأ متجر ومكمّلش', 'shoponly': '🏪 متجري من غير باقة', 'optout': 'بعت «وقف»',
};

/// «متجري» still a draft: how many of the steps it can't be sent for review without are left (MerchantReach.Drafts)
String _left(int k) => k <= 0 ? 'خلّص الخطوات، لسه مابعتوش' : k == 1 ? 'فاضل خطوة' : k == 2 ? 'فاضل خطوتين' : 'فاضل ${tj(k)} خطوات';

class _MerchantsPhonesScreenState extends State<MerchantsPhonesScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final text = TextEditingController();
  final pick = <int>{};
  String f = 'all', q = '';
  bool withC = false;   // also everyone who wrote to Sellybot's WhatsApp
  // (2026-12-01, like the web) 10 merchants a page; a search or a filter goes back to the first
  static const per = 10;
  int page = 1;
  final listTop = GlobalKey();
  Json? live;   // the «send» part, refreshed while a message goes out
  Timer? poll;

  @override
  void initState() {
    super.initState();
    pick.addAll(widget.preset);
    final it = ideaText(widget.idea);
    if (it != null) text.text = lastIdea = it;
  }

  @override
  void dispose() {
    poll?.cancel();
    text.dispose();
    super.dispose();
  }

  bool _match(BuildContext context, Json m) {
    if (!matches(m, q)) return false;
    final l = leftOf(context, m);
    switch (f) {
      case 'trial': return m.s('plan').isEmpty && l.days > 0;
      case 'paid': return m.s('plan').isNotEmpty && !m.b('planExpired');
      case 'expired': return l.days < 0;
      case 'new7': return newSince(m, 7);
      case 'idle3': return idleDays(m) >= 3;
      case 'never': return neverBack(m);
      case 'shop': return m.s('shop') == 'draft';
      case 'shoponly': return m.b('shopRent') && !(m.s('plan').isNotEmpty && !m.b('planExpired'));   // rents «متجري», no plan running
      case 'optout': return m.b('optOut');
    }
    return true;
  }

  // while a message goes out: ask again every 6 seconds (quietly, without the loading circle)
  void _watch(Json send) {
    poll?.cancel();
    if (!send.has('current')) return;
    poll = Timer(const Duration(seconds: 6), () async {
      try {
        final j = await Api.I.sa('merchants');
        if (mounted) setState(() => live = j.m('send'));
        if (mounted) _watch(j.m('send'));
      } catch (_) {
        poll = Timer(const Duration(seconds: 15), () => _watch(send));
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'رسايل للتجار',
      actions: [TextButton(onPressed: () { live = null; key.currentState?.reload(); }, child: const Text('حدّث'))],
      body: LoadView<Json>(
        key: key,
        load: () async {
          final j = await Api.I.sa('merchants');
          live = null;
          _watch(j.m('send'));
          return j;
        },
        builder: (context, d, reload) => _body(context, d),
      ),
    );
  }

  Widget _body(BuildContext context, Json d) {
    final s = Sb.of(context);
    final send = live ?? d.m('send');
    final all = d.ls('merchants');
    final list = all.where((m) => _match(context, m)).toList();
    final chosen = all.where((m) => pick.contains(m.i('id')) && canSend(m)).toList();
    final sendable = list.where(canSend).toList();
    final allOn = sendable.isNotEmpty && sendable.every((m) => pick.contains(m.i('id')));
    final lim = send.m('limits');
    final pages = list.isEmpty ? 1 : (list.length + per - 1) ~/ per;
    if (page > pages) page = pages;
    final shown = list.skip((page - 1) * per).take(per).toList();
    return Column(children: [
      Expanded(
        child: ListView(padding: const EdgeInsets.only(top: 12, bottom: 24), children: [
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              if (send.s('cant').isNotEmpty) ...[
                Note('رقم Sellybot مش جاهز: ${send.s('cant')}', color: s.err, icon: '📵', action: TextButton(onPressed: () => context.push('/wa'), child: const Text('سيرفر الواتساب'))),
                const SizedBox(height: 12),
              ],
              _now(context, send),
              const SizedBox(height: 12),
              CardBox(
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  const Text('✉️ رسالة للتجار على الواتساب', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
                  const SizedBox(height: 4),
                  Text('بتطلع من رقم واتساب Sellybot نفسه${send.s('number').isEmpty ? '' : ' (+${send.s('number')})'}. اكتب الرسالة، علّم على التجار تحت، ودوس «ابعت».',
                      style: TextStyle(color: s.muted, fontSize: 13)),
                  const SizedBox(height: 10),
                  _ideas(context, d),
                  const SizedBox(height: 10),
                  Field(text, 'الرسالة', multiline: true, maxLength: lim.i('maxText', 900), hint: 'أهلًا {المتجر} 👋 …', helper: 'اكتب {المتجر} ويتحط مكانها اسم متجر كل تاجر، و{لينك التقييم} ويتحط مكانها لينك التقييم الخاص بيه (يقيّم Sellybot من غير ما يدخل).', onChanged: (_) => setState(() {})),
                  if (text.text.trim().isNotEmpty) ...[
                    const SizedBox(height: 8),
                    _preview(context, chosen.isNotEmpty ? chosen.first : (all.isNotEmpty ? all.first : null)),
                  ],
                ]),
              ),
              const SizedBox(height: 10),
              CardBox(
                padding: const EdgeInsets.fromLTRB(4, 4, 12, 8),
                child: CheckboxListTile(
                  contentPadding: EdgeInsets.zero,
                  controlAffinity: ListTileControlAffinity.leading,
                  value: withC,
                  onChanged: send.i('contacts') == 0 ? null : (v) => setState(() => withC = v == true),
                  title: Text('📞 وكمان كل اللي كلّمونا على واتساب Sellybot (${send.i('contacts') == 0 ? 'لسه مفيش' : '${fmt(send.i('contacts'))} رقم'})', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14)),
                  subtitle: Text('مش تجار عندنا. بيوصلهم نفس الرسالة، و{الاسم} بيتحط مكانها اسمهم و{المتجر} بتتشال، وفي آخرها سطر «ابعت وقف». الرقم اللي مع تاجر مابيتبعتلوش مرتين.',
                      style: TextStyle(color: s.muted, fontSize: 12.5)),
                ),
              ),
              const SizedBox(height: 10),
              Note('عشان الرقم مايتقفلش: ${_pace(lim)}، ${fmt(lim.i('daily'))} رسالة في اليوم بالكتير للتلقائي والجماعي مع بعض (اتبعت ${fmt(send.i('sentDay'))} في آخر ٢٤ ساعة)، ومفيش إرسال بالليل.${send.i('autoWaiting') > 0 ? ' فيه ${fmt(send.i('autoWaiting'))} رسالة تلقائية مستنية دورها.' : ''} أي تاجر يرد بـ «وقف» مابيوصلوش حاجة تاني (${fmt(send.i('optouts'))} لحد دلوقتي).',
                  icon: '🛡️'),
              const SizedBox(height: 12),
              SearchBox(
                  hint: 'دوّر بالاسم أو الرقم أو الإيميل',
                  onChanged: (v) => setState(() {
                        q = v.trim();
                        page = 1;
                      })),
            ]),
          ),
          const SizedBox(height: 10),
          Chips<String>(
              values: _filters,
              selected: f,
              label: (v) => _fLabel[v]!,
              onSelect: (v) => setState(() {
                    f = v;
                    page = 1;
                  })),
          Padding(
            key: listTop,
            padding: const EdgeInsets.fromLTRB(8, 4, 16, 0),
            child: CheckboxListTile(
              contentPadding: EdgeInsets.zero,
              controlAffinity: ListTileControlAffinity.leading,
              value: allOn,
              onChanged: sendable.isEmpty ? null : (v) => setState(() { for (final m in sendable) { v == true ? pick.add(m.i('id')) : pick.remove(m.i('id')); } }),
              title: Text('علّم على الكل (${tj(sendable.length)})', style: const TextStyle(fontSize: 14)),
              // the ones on the other pages too, like the web's
              subtitle: pages > 1 ? Text('كل اللي في الفلتر ده، في كل الصفحات', style: TextStyle(color: s.muted, fontSize: 12)) : null,
            ),
          ),
          if (list.isEmpty) const EmptyState('مفيش تجار مطابقين', icon: '🔍'),
          for (final m in shown) Padding(padding: const EdgeInsets.fromLTRB(16, 0, 16, 8), child: _row(context, m)),
          if (list.isNotEmpty) _pager(context, list.length, pages),
          if (send.ls('history').isNotEmpty)
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 12, 16, 0),
              child: Section(title: '🧾 الرسايل اللي فاتت', children: [
                for (final o in send.ls('history'))
                  CardBox(
                    onTap: () => showResults(context, o.i('id')),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(_cut(o.s('text'), 90), style: const TextStyle(fontWeight: FontWeight.w600)),
                      const SizedBox(height: 4),
                      Text('${date(o.s('createdAt'))} · ${_doneLine(o)}${o.s('status') == 'stopped' ? ' · اتوقفت' : ''}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                    ]),
                  ),
              ]),
            ),
        ]),
      ),
      _sendBar(context, send, chosen),
    ]);
  }

  String lastIdea = '';

  /// «💡 رسايل جاهزة» (msg_ideas.dart, the web's MP_IDEAS): a tap puts one in the box. From «📞 تجارب محتاجة مكالمة» (?idea=calls or
  /// calls-done) its three messages come first, as «مقترحة» (msg_ideas.dart callIdeas)
  Widget _ideas(BuildContext context, Json d) {
    final s = Sb.of(context);
    final sug = widget.idea.startsWith('calls');
    // «💳 الباقات والعروض» (the user, 2026-12-11): the server builds them from the live plans, offers and coupons (PlanIdeas.cs)
    final plans = [for (final x in d.ls('planIdeas')) (x.s('icon'), x.s('name'), x.s('text') + appLinks)];
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      if (plans.isNotEmpty) ...[
        Text('💳 الباقات والعروض', style: TextStyle(color: s.muted, fontSize: 13)),
        const SizedBox(height: 6),
        _ideaRow(context, plans),
        const SizedBox(height: 10),
      ],
      if (sug) ...[
        Text('📞 مقترحة للي محتاجين مكالمة', style: TextStyle(color: s.muted, fontSize: 13)),
        const SizedBox(height: 6),
        _ideaRow(context, callIdeas),
        const SizedBox(height: 10),
      ],
      Text(sug ? '💡 رسايل تانية' : '💡 رسايل جاهزة', style: TextStyle(color: s.muted, fontSize: 13)),
      const SizedBox(height: 6),
      _ideaRow(context, msgIdeas),
    ]);
  }

  Widget _ideaRow(BuildContext context, List<(String, String, String)> ideas) => SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: Row(children: [
          for (final x in ideas)
            Padding(
              padding: const EdgeInsetsDirectional.only(end: 6),
              child: ChoiceChip(
                label: Text('${x.$1} ${x.$2}'),
                selected: lastIdea == x.$3 && text.text == x.$3,
                onSelected: (_) async {
                  if (text.text.trim().isNotEmpty && text.text != lastIdea) {
                    final ok = await confirm(context, title: 'تحط الرسالة الجاهزة؟', body: 'الرسالة اللي كاتبها هتتشال وتتحط مكانها «${x.$2}».', ok: 'حطها', cancel: 'لأ');
                    if (!ok) return;
                  }
                  setState(() {
                    text.text = lastIdea = x.$3;
                    final at = x.$3.indexOf('['), to = x.$3.indexOf(']');
                    text.selection = at >= 0 && to > at ? TextSelection(baseOffset: at, extentOffset: to + 1) : const TextSelection.collapsed(offset: 0);
                  });
                },
              ),
            ),
        ]),
      );

  Widget _preview(BuildContext context, Json? first) {
    final s = Sb.of(context);
    final name = first == null ? 'متجرك' : first.s('name');
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
      child: Text('شكلها عند «$name»:\n\n${text.text.trim().replaceAll('{المتجر}', name).replaceAll('{لينك التقييم}', 'https://sellybot.online/reviews.html?k=…')}', style: const TextStyle(fontSize: 13.5, height: 1.6)),
    );
  }

  Widget _row(BuildContext context, Json m) {
    final s = Sb.of(context);
    final ok = canSend(m), id = m.i('id');
    return Opacity(
      opacity: ok ? 1 : .55,
      child: CardBox(
        onTap: ok ? () => setState(() => pick.contains(id) ? pick.remove(id) : pick.add(id)) : null,
        child: Row(children: [
          Checkbox(value: pick.contains(id), onChanged: ok ? (v) => setState(() => v == true ? pick.add(id) : pick.remove(id)) : null),
          const SizedBox(width: 4),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(m.s('name'), style: const TextStyle(fontWeight: FontWeight.w700)),
              const SizedBox(height: 2),
              Text(m.s('phone').isEmpty ? 'مفيش رقم' : phoneText(m.s('phone')), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 13)),
              const SizedBox(height: 6),
              // «الباقة والخدمات»: the plan, then what he uses as icons (a tap on one says what it is)
              Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [planPill(context, m), ServiceIcons(m)]),
              const SizedBox(height: 6),
              Wrap(spacing: 6, runSpacing: 6, children: [
                if (m.b('optOut')) Pill('🚫 بعت «وقف»', color: s.err),
                if (m.s('shop') == 'draft' && m.i('shopLeft', -1) >= 0) Pill('🏗️ متجري: ${_left(m.i('shopLeft', -1))}'),
                if (m.s('shop') == 'draft' && m.b('shopBack')) Pill('رجّعناه للتعديل', color: s.warn),
                Pill('اتسجل ${date(m.s('created'))}'),
                if (m.s('lastAt').isNotEmpty) Pill('آخر ظهور ${ago(m.s('lastAt'))}'),
              ]),
            ]),
          ),
          if (m.s('phone').isNotEmpty) IconButton(tooltip: 'واتساب', onPressed: () => openWhatsApp(context, m.s('phone')), icon: const Text('💬', style: TextStyle(fontSize: 20))),
        ]),
      ),
    );
  }

  /// ‹ ١ ٢ … ٦ › and «١–١٠ من ٥٧ تاجر» (admin-growth.js pager); a new page scrolls back up to «علّم على الكل»
  Widget _pager(BuildContext context, int total, int pages) {
    final s = Sb.of(context);
    final from = (page - 1) * per + 1, to = page * per > total ? total : page * per;
    void go(int p) {
      if (p < 1 || p > pages || p == page) return;
      setState(() => page = p);
      final c = listTop.currentContext;
      if (c != null) Scrollable.ensureVisible(c, duration: const Duration(milliseconds: 250));
    }

    // the first, the last, and one each side of the current one; «…» in the gaps (0)
    final nums = <int>[];
    for (var p = 1; p <= pages; p++) {
      if (p == 1 || p == pages || (p - page).abs() <= 1) {
        nums.add(p);
      } else if (nums.isNotEmpty && nums.last != 0) {
        nums.add(0);
      }
    }
    Widget btn(Widget child, VoidCallback? on, {bool cur = false, String? tip}) {
      final b = SizedBox(
        width: 38,
        height: 38,
        child: TextButton(
          onPressed: on,
          style: TextButton.styleFrom(
            padding: EdgeInsets.zero,
            backgroundColor: cur ? s.brand : null,
            foregroundColor: cur ? Colors.white : s.ink,
            disabledForegroundColor: s.line,
            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10), side: BorderSide(color: cur ? s.brand : s.line)),
          ),
          child: child,
        ),
      );
      return Padding(padding: const EdgeInsets.symmetric(horizontal: 2), child: tip == null ? b : Tooltip(message: tip, child: b));
    }

    return Padding(
      key: const ValueKey('mpPager'),
      padding: const EdgeInsets.fromLTRB(12, 4, 12, 0),
      child: Column(children: [
        if (pages > 1)
          Wrap(alignment: WrapAlignment.center, runSpacing: 4, children: [
            btn(const Icon(Icons.chevron_right_rounded), page > 1 ? () => go(page - 1) : null, tip: 'السابق'),
            for (final p in nums)
              p == 0
                  ? SizedBox(width: 22, height: 38, child: Center(child: Text('…', style: TextStyle(color: s.muted))))
                  : btn(Text(fmt(p), style: const TextStyle(fontWeight: FontWeight.w700)), () => go(p), cur: p == page),
            btn(const Icon(Icons.chevron_left_rounded), page < pages ? () => go(page + 1) : null, tip: 'التالي'),
          ]),
        const SizedBox(height: 6),
        Text('${fmt(from)}–${fmt(to)} من ${tj(total)}', style: TextStyle(color: s.muted, fontSize: 12.5)),
      ]),
    );
  }

  Widget _sendBar(BuildContext context, Json send, List<Json> chosen) {
    final s = Sb.of(context);
    final c = withC ? send.i('contacts') : 0, k = chosen.length + c;
    final lim = send.m('limits');
    // who never wrote to our number gets the app's notification, not WhatsApp (SellyPace.cs)
    final bell = chosen.where((m) => !m.b('wrote')).length, wa = k - bell, days = (wa / lim.i('daily', 20)).ceil();
    final mins = wa == 0 ? 0 : _etaMin(lim, wa);
    final blocked = k == 0 || (wa > 0 && (send.s('cant').isNotEmpty || send.has('current')));
    return Material(
      color: s.card,
      elevation: 8,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
          child: Row(children: [
            Expanded(
              child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(k == 0 ? 'علّم على التجار اللي عايز تبعتلهم' : 'معلّم على ${[if (chosen.isNotEmpty) tj(chosen.length), if (c > 0) '${fmt(c)} رقم كلّمونا'].join(' + ')}', style: const TextStyle(fontWeight: FontWeight.w700)),
                if (k > 0)
                  Text([if (wa > 0) '${fmt(wa)} واتساب، ${days > 1 ? 'على حوالي ${days == 2 ? 'يومين' : '${fmt(days)} ${days <= 10 ? 'أيام' : 'يوم'}'}' : mins < 60 ? 'حوالي ${fmt(mins)} دقيقة' : 'حوالي ${fmt((mins / 6).round() / 10)} ساعة'}', if (bell > 0) '${fmt(bell)} إشعار على الأبلكيشن (عمرهم ما كتبولنا)'].join(' · '), style: TextStyle(color: s.muted, fontSize: 12.5)),
                if (send.has('current')) Text('استنى الرسالة اللي بتتبعت تخلص', style: TextStyle(color: s.warn, fontSize: 12.5)),
              ]),
            ),
            const SizedBox(width: 10),
            if (k > 0) TextButton(onPressed: () => setState(() { pick.clear(); withC = false; }), child: const Text('شيل العلامات')),
            FilledButton(onPressed: blocked ? null : () => _send(context, send, chosen), child: Text(k == 0 ? 'ابعت' : 'ابعت لـ ${fmt(k)}')),
          ]),
        ),
      ),
    );
  }

  Future<void> _send(BuildContext context, Json send, List<Json> chosen) async {
    final msg = text.text.trim();
    if (msg.length < 2) {
      toast(context, 'اكتب الرسالة الأول.', error: true);
      return;
    }
    final lim = send.m('limits');
    final c = withC ? send.i('contacts') : 0;
    if (chosen.isEmpty && c == 0) return;
    final bell = chosen.where((m) => !m.b('wrote')).length, wa = chosen.length - bell + c;
    final yes = await confirm(context,
        title: 'تبعت الرسالة لـ ${[if (chosen.isNotEmpty) tj(chosen.length), if (c > 0) '${fmt(c)} رقم كلّمونا'].join(' و')}؟',
        body: [
          if (wa > 0) '${fmt(wa)} كتبولنا قبل كده: هتوصلهم على الواتساب من رقم Sellybot، ${_pace(lim)}، ${fmt(lim.i('daily'))} في اليوم بالكتير، ومفيش إرسال بالليل. تقدر توقفها في أي وقت.',
          if (bell > 0) '${fmt(bell)} عمرهم ما كتبولنا: هيوصلهم إشعار على الأبلكيشن وجرس لوحة التحكم بدل الواتساب، عشان رقمنا مايتقيّدش.',
        ].join('\n'),
        ok: 'ابعت',
        cancel: 'لسه');
    if (!yes || !context.mounted) return;
    try {
      final r = await Api.I.sa('merchants-send', body: {'ids': chosen.map((m) => m.i('id')).toList(), 'contacts': c > 0, 'text': msg});
      if (!context.mounted) return;
      toast(context, '${[if (r.i('queued') > 0) 'بدأ الإرسال لـ ${fmt(r.i('queued'))} رقم', if (r.i('notified') > 0) 'إشعار وصل لـ ${tj(r.i('notified'))}'].join('، و')}${r.i('skipped') > 0 ? ' (${fmt(r.i('skipped'))} بعتوا «وقف» ومش هيوصلهم)' : ''} ✅');
      setState(() {
        pick.clear();
        withC = false;
        text.clear();
        live = r;
      });
      _watch(r);
    } catch (e) {
      if (context.mounted) toast(context, errText(e), error: true);
    }
  }

  // ---------- the message going out now ----------
  Widget _now(BuildContext context, Json send) {
    final s = Sb.of(context);
    if (!send.has('current')) return const SizedBox.shrink();
    final o = send.m('current');
    final mine = o.b('mine'), paused = o.s('status') == 'paused';
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          const Expanded(child: Text('📤 بتتبعت دلوقتي', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5))),
          Pill(paused ? 'واقفة مؤقتًا' : 'شغالة', color: paused ? s.warn : s.info),
        ]),
        const SizedBox(height: 6),
        if (!mine) Text('فيه عرض بيتبعت من لوحة متجر Sellybot نفسه. استنى لما يخلص.', style: TextStyle(color: s.muted, fontSize: 13)),
        if (mine) Text(_cut(o.s('text'), 160), style: TextStyle(color: s.muted, fontSize: 13)),
        const SizedBox(height: 8),
        Progress(o),
        if (o.s('note').isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: Text(o.s('note'), style: TextStyle(color: s.muted, fontSize: 12.5))),
        if (mine) ...[
          const SizedBox(height: 10),
          Wrap(spacing: 8, runSpacing: 8, children: [
            paused
                ? BusyButton('▶️ كمّل', onPressed: () => _control(o.i('id'), 'resume'))
                : BusyButton('⏸️ وقّف مؤقتًا', ghost: true, onPressed: () => _control(o.i('id'), 'pause')),
            BusyButton('⏹️ وقّف الباقي', ghost: true, danger: true, onPressed: () async {
              if (await confirm(context, title: 'توقف باقي الرسالة؟', body: 'اللي لسه ماتبعتلهمش مش هيوصلهم حاجة. اللي اتبعت خلاص اتبعت.', ok: 'وقّف الباقي', cancel: 'سيبها', danger: true)) {
                await _control(o.i('id'), 'stop');
              }
            }),
            OutlinedButton(onPressed: () => showResults(context, o.i('id')), child: const Text('📋 نتيجة كل رقم')),
          ]),
        ],
      ]),
    );
  }

  Future<void> _control(int id, String what) async {
    final r = await Api.I.sa('merchants-control', body: {'id': id, 'do': what});
    if (!mounted) return;
    setState(() => live = r);
    _watch(r);
    toast(context, what == 'stop' ? 'اتوقفت ✅' : what == 'pause' ? 'وقفت مؤقتًا' : 'كمّلت ✅');
  }
}

String _cut(String t, int n) => t.length > n ? '${t.substring(0, n)}…' : t;

String _doneLine(Json o) {
  final c = o.m('counts');
  final ok = c.i('delivered'), out = c.i('sent'), bad = c.i('failed');
  return '✓✓ وصل ${fmt(ok)} من ${fmt(o.i('total'))}${out > 0 ? ' · ✓ لسه ماوصلش ${fmt(out)}' : ''}${bad > 0 ? ' · ✗ فشل ${fmt(bad)}' : ''}';
}

/// sent / failed / skipped of one message, as a bar and its numbers
class Progress extends StatelessWidget {
  final Json o;
  const Progress(this.o, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final c = o.m('counts');
    final total = o.i('total') == 0 ? 1 : o.i('total');
    final ok = c.i('delivered'), out = c.i('sent'), read = c.i('read'), done = ok + out, bad = c.i('failed'), skip = c.i('skipped'), wait = c.i('waiting') + c.i('sending'), stop = c.i('stopped');
    Widget part(int v, Color col) => v == 0 ? const SizedBox.shrink() : Expanded(flex: v, child: Container(color: col));
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      ClipRRect(
        borderRadius: BorderRadius.circular(99),
        child: SizedBox(
          height: 10,
          child: Row(children: [part(ok, s.ok), part(out, s.ok.withValues(alpha: .45)), part(bad, s.err), part(skip, s.muted), part(total - done - bad - skip > 0 ? total - done - bad - skip : 0, s.line)]),
        ),
      ),
      const SizedBox(height: 6),
      Wrap(spacing: 12, runSpacing: 4, children: [
        Text('✓✓ وصل ${fmt(ok)} من ${fmt(o.i('total'))}', style: const TextStyle(fontSize: 13)),
        if (read > 0) Text('👁 قرأها ${fmt(read)}', style: TextStyle(color: s.ok, fontSize: 13)),
        if (out > 0) Text('✓ لسه ماوصلش ${fmt(out)}', style: TextStyle(color: s.warn, fontSize: 13)),
        if (wait > 0) Text('فاضل ${fmt(wait)}', style: TextStyle(color: s.muted, fontSize: 13)),
        if (bad > 0) Text('✗ فشل ${fmt(bad)}', style: TextStyle(color: s.err, fontSize: 13)),
        if (skip > 0) Text('اتشال ${fmt(skip)}', style: TextStyle(color: s.muted, fontSize: 13)),
        if (stop > 0) Text('ردّوا «وقف» ${fmt(stop)}', style: TextStyle(color: s.muted, fontSize: 13)),
      ]),
    ]);
  }
}

// sent = ✓ left Sellybot's number, delivered = ✓✓ reached the merchant's phone, readAt = 👁 read (the web's admin-growth.js ST)
const _st = {'waiting': '⏳ في الدور', 'sending': '⏳ بيتبعت', 'sent': '✓ لسه ماوصلش', 'delivered': '✓✓ وصل', 'failed': '✗ فشل', 'skipped': 'اتشال'};
const _resF = [('all', 'الكل'), ('ok', '✓✓ وصل'), ('read', '👁 قرأها'), ('out', '✓ لسه ماوصلش'), ('bad', '✗ فشل'), ('wait', '⏳ في الدور')];
bool _in(Json r, String f) => switch (f) {
      'ok' => r.s('status') == 'delivered',
      'read' => r.s('readAt').isNotEmpty,
      'out' => r.s('status') == 'sent',
      'bad' => r.s('status') == 'failed',
      'wait' => r.s('status') == 'waiting' || r.s('status') == 'sending',
      _ => true,
    };
String _why(String t) => RegExp(r'NOT_ON_WHATSAPP|NOT_REGISTERED|not on whatsapp|مش على واتساب', caseSensitive: false).hasMatch(t)
    ? 'الرقم ده مش على واتساب'
    : RegExp(r'INSTANCE_NOT_READY|not connected', caseSensitive: false).hasMatch(t)
        ? 'رقم Sellybot ماكانش متوصل ساعتها'
        : t;
String _when(Json r) => r.s('status') == 'failed'
    ? _why(r.s('note'))
    : r.s('readAt').isNotEmpty
        ? 'قراها ${ago(r.s('readAt'))}'
        : r.s('deliveredAt').isNotEmpty
            ? 'وصلت ${ago(r.s('deliveredAt'))}'
            : r.s('sentAt').isNotEmpty
                ? 'اتبعتت ${ago(r.s('sentAt'))}'
                : r.s('note');

/// every number of one message and what became of it (the web's «📋 مين وصله ومين لأ»), filtered by what became of it, 10 a page
/// (the paging sweep, 2026-12-13: the answer has every number, so the pages are cut here; another filter starts at page 1)
Future<void> showResults(BuildContext context, int id) {
  var f = 'all';
  var pg = 1;
  final top = GlobalKey();
  return showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (context) => DraggableScrollableSheet(
        expand: false,
        initialChildSize: .7,
        maxChildSize: .95,
        builder: (context, scroll) => LoadView<Json>(
          load: () => Api.I.sa('merchants-results', q: {'id': '$id'}),
          builder: (context, d, reload) => StatefulBuilder(builder: (context, setSheet) {
            final s = Sb.of(context);
            final rows = d.ls('rows');
            final shown = rows.where((r) => _in(r, f)).toList();
            final p = pg.clamp(1, pagesOf(shown.length));
            return ListView(controller: scroll, padding: const EdgeInsets.fromLTRB(16, 0, 16, 24), children: [
              const Text('📋 مين وصله ومين لأ', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 17)),
              const SizedBox(height: 6),
              Text(d.s('text'), style: TextStyle(color: s.muted, fontSize: 13)),
              const SizedBox(height: 10),
              Progress(d),
              const SizedBox(height: 10),
              Wrap(spacing: 6, runSpacing: 6, children: [
                for (final x in _resF)
                  if (x.$1 == 'all' || rows.any((r) => _in(r, x.$1)))
                    ChoiceChip(
                      label: Text('${x.$2} (${fmt(rows.where((r) => _in(r, x.$1)).length)})'),
                      selected: f == x.$1,
                      onSelected: (_) => setSheet(() {
                        f = x.$1;
                        pg = 1;
                      }),
                    ),
              ]),
              const SizedBox(height: 6),
              Text('✓ خرجت من رقم Sellybot · ✓✓ وصلت موبايل التاجر · 👁 قراها', key: top, style: TextStyle(color: s.muted, fontSize: 12)),
              for (final r in pageOf(shown, p))
                ListTile(
                  contentPadding: EdgeInsets.zero,
                  title: Text(r.b('contact') ? '📞 ${r.s('name').isEmpty ? 'كلّمنا' : r.s('name')}' : r.s('name')),
                  subtitle: Text([phoneText(r.s('phone')), if (_when(r).isNotEmpty) _when(r)].join(' · '), style: TextStyle(color: s.muted, fontSize: 12.5)),
                  trailing: Wrap(spacing: 4, children: [
                    Pill(_st[r.s('status')] ?? r.s('status'), color: r.s('status') == 'failed' ? s.err : r.s('status') == 'sent' ? s.warn : r.s('status') == 'delivered' ? s.ok : null),
                    if (r.s('readAt').isNotEmpty) Pill('👁', color: s.ok),
                    if (r.b('stopped')) Pill('ردّ «وقف»', color: s.err),
                  ]),
                ),
              if (shown.length > 10)
                PageNav(
                  page: p,
                  pages: pagesOf(shown.length),
                  total: shown.length,
                  say: (k) => '${fmt(k)} رقم',
                  onGo: (k) {
                    setSheet(() => pg = k);
                    pageTop(top, fallback: scroll);
                  },
                ),
            ]);
          }),
        ),
      ),
    );
}

/// the batches' pace in words (Offers.Pace): «على دفعات: كل 5 رسايل ورا بعض (…) وبعدين راحة 3 دقايق لـ 5 دقايق»
String _secs(int s) { final m = (s / 60).round(); return s < 60 ? '${fmt(s)} ثانية' : m == 1 ? 'دقيقة' : m == 2 ? 'دقيقتين' : '${fmt(m)} ${m <= 10 ? 'دقايق' : 'دقيقة'}'; }
String _pace(Json l) => l.i('batch', 5) == 1 ? 'رسالة كل ${fmt((l.i('gapMin') / 60).round())} لـ ${_secs(l.i('gapMax'))}' : 'على دفعات: كل ${fmt(l.i('batch', 5))} رسايل ورا بعض (بين الواحدة والتانية ${fmt(l.i('gapMin', 10))}-${fmt(l.i('gapMax', 20))} ثانية) وبعدين راحة ${_secs(l.i('restMin', 180))} لـ ${_secs(l.i('restMax', 300))}';
int _etaMin(Json l, int n) {
  final b = l.i('batch', 5) < 1 ? 1 : l.i('batch', 5);
  final gap = (l.i('gapMin', 10) + l.i('gapMax', 20)) / 2, rest = (l.i('restMin', 180) + l.i('restMax', 300)) / 2;
  final rests = (n / b).ceil() - 1;
  return ((n * gap + (rests < 0 ? 0 : rests) * (rest - gap)) / 60).ceil();
}
