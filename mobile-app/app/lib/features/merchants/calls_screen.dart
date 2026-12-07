// «📞 تجارب محتاجة مكالمة» (admin-calls.js on the web, TrialCalls.cs on the server, the user 2026-12-07): who to call to set the
// trial up together. First everyone who answered «ظبطهولي» on Sellybot's WhatsApp and wasn't called yet («🙋 طلب مساعدة»), then the
// trials of the last 72 hours with no channel linked (WhatsApp, Messenger, Instagram, Telegram). Each card: the store, the owner's
// number, how long the trial has run, data / channel / where they signed up, and «📞 اتصل» / «💬 واتساب» (from the admin's phone, a
// ready text) / «📱 ابعتله من رقم Sellybot» (store-wa) / «✓ اتكلمت معاه» (moves it to «اتكلّموا» with the admin's name and time).
//   GET superadmin.ashx?action=trial-calls&f=wait|asked|done&q=&page=  (10 a page from the server, the counts follow the search)
//   POST trial-call {id, do: done|undo|note, note, f, q, page}  (answers the page again)
// A new «ظبطهولي» arrives live as an event of type "setup" (AdminApp.cs): the list loads again.
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import '../stores/widgets.dart' show SmallAction, SmallBusy, ltr;
import '../wa/widgets.dart' show PageNav;

const _filters = ['wait', 'asked', 'done'];
const _fLabel = {'wait': '⏳ مستنيين مكالمة', 'asked': '🙋 طلبوا «ظبطهولي»', 'done': '✓ اتكلّموا'};
const _src = {'fb': '📣 إعلان فيسبوك/إنستجرام', 'web': '🌐 الموقع', 'wa': '💬 واتساب Sellybot', 'app': '📱 الأبلكيشن', 'old': 'قبل ما نعرف المصدر'};

/// 201077700001 → 01077700001 (an Egyptian number the way people write it); others with their +
String _local(String p) => RegExp(r'^20\d{10}$').hasMatch(p) ? '0${p.substring(2)}' : p.isEmpty ? '' : '+$p';

class TrialCallsScreen extends StatefulWidget {
  const TrialCallsScreen({super.key});
  @override
  State<TrialCallsScreen> createState() => _TrialCallsScreenState();
}

class _TrialCallsScreenState extends State<TrialCallsScreen> {
  String f = 'wait', q = '';
  int page = 1;
  Json? data;
  Object? error;
  bool loading = false;
  int seq = 0;
  StreamSubscription<Json>? sub;
  final scroll = ScrollController();

  @override
  void initState() {
    super.initState();
    load();
    // a merchant answered «ظبطهولي» on Sellybot's WhatsApp: the list follows
    sub = Live.I.events.stream.listen((e) {
      if (e.s('type') == 'setup') load();
    });
  }

  @override
  void dispose() {
    sub?.cancel();
    scroll.dispose();
    super.dispose();
  }

  /// this filter, this search, this page; the old page stays on screen while the next one loads
  Future<void> load({bool fresh = false, bool top = false}) async {
    final my = ++seq;
    setState(() {
      loading = true;
      if (fresh) data = null;
    });
    try {
      final d = await Api.I.sa('trial-calls', q: {'f': f, 'page': '$page', if (q.trim().isNotEmpty) 'q': q.trim()});
      if (!mounted || my != seq) return;
      _took(d);
      if (top && scroll.hasClients) scroll.animateTo(0, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() {
        error = e;
        loading = false;
      });
      if (data != null) toast(context, errText(e), error: true);
    }
  }

  void _took(Json d) {
    setState(() {
      data = d;
      page = d.i('page', 1);
      error = null;
      loading = false;
    });
    // the menu's count is every row still waiting (the web's clCount)
    if (d.i('waiting') != Badges.I.n('calls') || d.i('asked') != Badges.I.n('callsAsked')) Badges.I.refresh();
  }

  /// done / undo / note: the server answers the page again
  Future<void> _act(Json r, String what) async {
    String? note;
    if (what == 'done' || what == 'note') {
      note = await prompt(context,
          title: what == 'done' ? 'اتكلمت مع «${r.s('name')}»؟' : 'ملاحظة',
          body: what == 'done'
              ? 'هيتشال من القايمة ويتحط في «اتكلّموا» باسمك. لو حابب اكتب ملاحظة (مثلًا: «هيبعت منتجاته بكرة»).'
              : 'ملاحظة على «${r.s('name')}» (تفضل معاه في القايمة).',
          initial: r.s('note'),
          hint: 'اختياري',
          multiline: true,
          maxLength: 500,
          ok: what == 'done' ? '✓ اتكلمت معاه' : 'احفظ');
      if (note == null || !mounted) return;
    }
    seq++;   // a load already on its way would bring the page from before
    final d = await Api.I.sa('trial-call', body: {'id': r.i('id'), 'do': what, 'f': f, 'q': q.trim(), 'page': page, 'note': ?note});
    if (!mounted) return;
    _took(d);
    toast(context, what == 'done' ? 'اتعلّم «اتكلمت معاه» ✓' : what == 'undo' ? 'رجع للقايمة' : 'الملاحظة اتحفظت');
  }

  Future<void> _fromSellybot(Json r) async {
    final t = await prompt(context,
        title: 'رسالة واتساب لـ «${r.s('name')}»',
        body: 'هتروح دلوقتي من رقم واتساب Sellybot لـ ${ltr(_local(r.s('phone')))}، ورده هيوصل على رقم Sellybot (محادثاتي).',
        initial: r.s('waText'),
        multiline: true,
        required: true,
        maxLength: 900,
        ok: 'ابعت');
    if (t == null || t.isEmpty || !mounted) return;
    try {
      await Api.I.sa('store-wa', body: {'id': r.i('id'), 'text': t});
      if (mounted) toast(context, 'الرسالة اتبعتت على الواتساب ✅');
    } catch (e) {
      if (mounted) toast(context, 'الرسالة ماتبعتتش: ${errText(e)}', error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final n = data?.m('counts');
    return SbPage(
      title: '📞 تجارب محتاجة مكالمة',
      body: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const SizedBox(height: 12),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: 16),
          child: SearchBox(
            hint: 'اسم المتجر، المعرّف، الإيميل، أو الموبايل',
            initial: q,
            delay: const Duration(milliseconds: 350),
            onChanged: (v) {
              q = v;
              page = 1;
              load(top: true);
            },
          ),
        ),
        const SizedBox(height: 8),
        Chips<String>(
          values: _filters,
          selected: f,
          label: (v) => _fLabel[v]!,
          count: n == null ? null : (v) => n.i(v),
          onSelect: (v) {
            if (v == f) return;
            f = v;
            page = 1;
            load(fresh: true);
          },
        ),
        SizedBox(height: 6, child: loading && data != null ? const Align(alignment: Alignment.bottomCenter, child: LinearProgressIndicator(minHeight: 2)) : null),
        Expanded(child: _body(context)),
      ]),
    );
  }

  Widget _body(BuildContext context) {
    final d = data;
    if (d == null) {
      if (error != null && !loading) return ErrorState(message: errText(error!), onRetry: load);
      return const Center(child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator()));
    }
    final l = d.ls('rows');
    final kids = <Widget>[
      Note('اللي بدأوا «المجانية» في آخر ${fmt(d.i('hours', 72))} ساعة ولسه مربطوش أي قناة، واللي ردّوا «ظبطهولي» على واتساب Sellybot (فوق، بعلامة «🙋 طلب مساعدة»). '
          'كلّمهم وظبطلهم المساعد سوا، وبعدها دوس «✓ اتكلمت معاه».'),
      if (l.isEmpty)
        CardBox(
            child: q.trim().isNotEmpty
                ? const EmptyState('مفيش حد مطابق للبحث', icon: '🔍')
                : f == 'done'
                    ? const EmptyState('لسه محدش اتعلّم عليه «اتكلمت معاه»', icon: '📞')
                    : f == 'asked'
                        ? const EmptyState('محدش طالب «ظبطهولي» ومستني دلوقتي', icon: '🎉')
                        : const EmptyState('مفيش تجارب جديدة مستنية مكالمة دلوقتي 👌', icon: '🎉'))
      else
        for (final r in l) _card(context, r),
      PageNav(
        page: d.i('page', 1),
        pages: d.i('pages', 1),
        total: d.i('total'),
        say: (k) => '${fmt(k)} تاجر',
        onGo: (p) {
          page = p;
          load(top: true);
        },
      ),
    ];
    return RefreshIndicator(
      onRefresh: load,
      child: ListView.separated(
        controller: scroll,
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 96),
        itemCount: kids.length,
        separatorBuilder: (_, _) => const SizedBox(height: 12),
        itemBuilder: (_, i) => kids[i],
      ),
    );
  }

  Widget _chip(BuildContext context, String text, bool? ok) {
    final s = Sb.of(context);
    return Pill(text, color: ok == null ? s.muted : ok ? s.ok : s.err);
  }

  Widget _card(BuildContext context, Json r) {
    final s = Sb.of(context);
    final asked = r.b('asked'), done = r.s('doneAt').isNotEmpty && !asked;
    final phone = r.s('phone');
    final ch = [if (r.b('wa')) 'واتساب', if (r.b('fb')) 'مسنجر', if (r.b('ig')) 'إنستجرام', if (r.b('tg')) 'تيليجرام'];
    final when = r.s('trialAt').isNotEmpty ? 'بدأ التجربة ${ago(r.s('trialAt'))}' : r.s('plan').isNotEmpty ? 'باقة «${r.s('plan')}»' : 'لسه مااختارش «المجانية»';
    return CardBox(
      key: ValueKey('cl-${r.i('id')}'),
      border: asked ? s.warn.withValues(alpha: .6) : null,
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
          InkWell(
            onTap: () => context.push('/stores/${r.i('id')}'),
            child: Text(r.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
          ),
          if (asked) Pill('🙋 طلب مساعدة · ${ago(r.s('askedAt'))}${r.i('asks') > 1 ? ' · ${fmt(r.i('asks'))} مرات' : ''}', color: s.warn),
          if (done) Pill('✓ اتكلمنا · ${r.s('doneBy')} · ${ago(r.s('doneAt'))}', color: s.ok),
        ]),
        const SizedBox(height: 6),
        Text([if (phone.isNotEmpty) '📱 ${ltr(_local(phone))}', when, ltr(r.s('slug'))].join(' · '), style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
        const SizedBox(height: 8),
        Wrap(spacing: 6, runSpacing: 6, children: [
          _chip(context, r.b('data') ? '📚 ضاف داتا' : '📚 مفيش داتا', r.b('data')),
          _chip(context, ch.isNotEmpty ? '🔗 ربط ${ch.join(' و')}' : '🔗 مربطش قناة', ch.isNotEmpty),
          _chip(context, _src[r.s('src')] ?? r.s('src'), null),
        ]),
        if (r.s('note').isNotEmpty) ...[
          const SizedBox(height: 8),
          Container(
            width: double.infinity,
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
            decoration: BoxDecoration(color: s.muted.withValues(alpha: .10), borderRadius: BorderRadius.circular(10)),
            child: Text('📝 ${r.s('note')}', style: TextStyle(color: s.ink, fontSize: 13.5, height: 1.6)),
          ),
        ],
        const SizedBox(height: 10),
        Wrap(spacing: 6, runSpacing: 6, children: [
          if (phone.isNotEmpty) ...[
            SmallAction('📞 اتصل', onPressed: () => openUrl(context, 'tel:+$phone')),
            SmallAction('💬 واتساب', onPressed: () => openWhatsApp(context, phone, r.s('waText'))),
            SmallAction('📱 ابعتله من رقم Sellybot', onPressed: () => _fromSellybot(r)),
          ],
          if (done) SmallBusy('↩️ رجّعه للقايمة', onPressed: () => _act(r, 'undo')) else SmallBusy('✓ اتكلمت معاه', onPressed: () => _act(r, 'done')),
          SmallBusy(r.s('note').isNotEmpty ? '📝 عدّل الملاحظة' : '📝 ملاحظة', onPressed: () => _act(r, 'note')),
        ]),
      ]),
    );
  }
}
