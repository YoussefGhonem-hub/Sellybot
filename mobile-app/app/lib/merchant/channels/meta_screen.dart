// /m/meta «مسنجر وإنستجرام» (api/meta.ashx, MetaHandler in Meta.cs), the web's data-panel="social":
//   - «ضيفنا على صفحتك» (MetaEasy, only when the admin opened it or there's an ask): the steps to add Sellybot's Facebook account to
//     the Page in the language of the owner's Facebook, the Page link and @instagram (easy {pageUrl, igUser}), the ask's state
//     (pending / problem / done), «تعديل الطلب», «إلغاء الطلب» (easy-cancel, red)
//   - per channel (fb when the plan has messenger, ig when it has instagram): pick the Page / account when Meta sent several (pick),
//     «المساعد بيرد» (enable), the numbers, «افتح المسنجر وجرّب», «🔄 جدّد الربط» (resubscribe), «إلغاء الربط» (unlink, red)
//   - the owner's own Meta app is hidden on the web (MT_OWN_APP = false), so it isn't here
//   - in tabs, like the web's #mtTabs (the user, 2026-12-28): «الربط» (ضيفنا على صفحتك) · «صفحتك وحسابك» (the two channels) · «معلومات»;
//     /m/meta?tab=link|pages|info, else «صفحتك وحسابك» once a Page or an account is linked (me.linked)
// Every POST answers with the whole state.
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../core/sales.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart';
import 'quiet_time.dart';

const _mt = {
  'fb': (name: 'المسنجر', lock: 'messenger', on: 'المساعد بيرد على المسنجر', tryIt: '💬 افتح المسنجر وجرّب', pick: 'اختار صفحة متجرك:', icon: '💬', title: 'مسنجر صفحتك', sub: 'رسايل صفحة متجرك على فيسبوك.'),
  'ig': (name: 'الإنستجرام', lock: 'instagram', on: 'المساعد بيرد على الدايركت', tryIt: '📸 افتح الدايركت وجرّب', pick: 'اختار حساب متجرك:', icon: '📸', title: 'دايركت الإنستجرام', sub: 'رسايل حساب متجرك على الإنستجرام.'),
};

class MMetaScreen extends StatefulWidget {
  final String tab;   // ?tab= (the web's #social/<tab>)
  const MMetaScreen({super.key, this.tab = ''});
  @override
  State<MMetaScreen> createState() => _MMetaScreenState();
}

class _MMetaScreenState extends State<MMetaScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  Json? fresh;
  String top = '';
  bool topOk = false, stepsOpen = false, filled = false;
  String lang = 'ar';
  final page = TextEditingController(), ig = TextEditingController();

  @override
  void dispose() {
    page.dispose();
    ig.dispose();
    super.dispose();
  }

  Future<Json> _load() async {
    final d = asJson(await Api.I.get('meta.ashx'));
    fresh = null;
    if (!filled) _fill(d);
    return d;
  }

  void _fill(Json d) {
    filled = true;
    final r = _ask(d);
    page.text = r?.s('pageUrl') ?? '';
    ig.text = r != null && r.s('igUser').isNotEmpty ? '@${r.s('igUser')}' : '';
  }

  /// the ask so far (one that was done and unlinked since starts again from scratch)
  Json? _ask(Json mt) {
    final r = mt.m('easy').mOrNull('request');
    final fbLinked = mt.m('fb').mOrNull('link') != null;
    if (r != null && r.s('status') == 'done' && !fbLinked) return null;
    return r;
  }

  Future<void> _post(String action, Json body, String? ok, {String? ch}) async {
    try {
      final d = asJson(await Api.I.post('meta.ashx', {'channel': ?ch, ...body}, q: {'action': action}));
      if (!mounted) return;
      setState(() {
        fresh = d;
        top = '';
      });
      if (ok != null) toast(context, ok);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    if (!Me.I.value.b('meta')) {
      return const SbPage(title: 'مسنجر وإنستجرام', body: EmptyState('مسنجر وإنستجرام مش متاحين لمتجرك دلوقتي.', icon: '💬'));
    }
    final lk = Me.I.value.m('linked');
    return PfPage(
      title: 'مسنجر وإنستجرام',
      tab: widget.tab.isNotEmpty ? widget.tab : lk.b('fb') || lk.b('ig') ? 'pages' : 'link',
      actions: [IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: () => key.currentState?.reload())],
      onRefresh: () async {
        await key.currentState?.reload();
      },
      tabs: [
        ('link', 'الربط', (_) => const <Widget>[]),
        ('pages', 'صفحتك وحسابك', (_) => const <Widget>[]),
        ('info', 'معلومات', (_) => const <Widget>[]),
      ],
      views: LoadView<Json>(
          key: key,
          load: _load,
          refresh: false,   // each tab pulls to refresh by itself (pfPane)
          builder: (context, d, reload) {
            final mt = fresh ?? d;
            return TabBarView(children: [
              pfPane('link', reload, (context) => _linkTab(context, mt)),
              pfPane('pages', reload, (context) => _pagesTab(context, mt)),
              pfPane('info', reload, _infoTab),
            ]);
          }),
    );
  }

  /// «الربط»: «ضيفنا على صفحتك» (the steps, the ask and its state); a merchant's stores and the Page each one answers on
  List<Widget> _linkTab(BuildContext context, Json mt) => [
        const PfLead('نفس المساعد، بنفس داتا متجرك وطريقة كلامه، يرد على رسايل صفحتك على فيسبوك والدايركت على الإنستجرام.'),
        if (top.isNotEmpty) Msg(top, ok: topOk),
        if (mt.ls('stores').length > 1) GroupChannels(mt.ls('stores')),
        if (mt.has('easy')) _easy(context, mt) else Note('🚧 الربط بالمسنجر والإنستجرام هيتفتح لمتجرك قريب جدًا. أول ما يجهز هتلاقي خطواته هنا.', color: Sb.of(context).info),
      ];

  /// «صفحتك وحسابك»: each channel's state, on/off, the customers it brought, unlinking
  List<Widget> _pagesTab(BuildContext context, Json mt) => [
        if (top.isNotEmpty) Msg(top, ok: topOk),
        if (Me.I.can('messenger')) _channel(context, mt, 'fb'),
        if (Me.I.can('instagram')) _channel(context, mt, 'ig'),
      ];

  /// «معلومات»: how it works, and what the 24 hours mean
  List<Widget> _infoTab(BuildContext context) {
    final s = Sb.of(context);
    return [
      Panel(
        title: 'إزاي بيشتغل؟',
        children: [Steps([
          const ('بالطريقة الرسمية، ومن غير باسوردات', 'بتضيف حساب Sellybot على صفحتك بصلاحية الرسايل والكومنتات بس وإحنا نربطها. مفيش باسوردات بتتبعتلنا.'),
          const ('رد في ثواني', 'أي رسالة توصل لصفحتك أو للدايركت، المساعد يرد عليها من داتا متجرك، ويفهم كمان صور المنتجات.'),
          ('لو رديت بنفسك بيسكت', 'لما ترد على زبون بنفسك، المساعد يسيبلك المحادثة دي ${quietWords(quietNow())}. غيّر المدة من «المساعد».'),
          const ('من نفس رصيدك', 'كل رد بيتحسب رسالة من رصيد باقتك، زي الموقع والواتساب بالظبط.'),
        ])],
      ),
      Text('فيسبوك وإنستجرام بيسمحوا بالرد على الزبون لحد 24 ساعة من آخر رسالة بعتها، والمساعد بيرد في ثواني، فده مش بيأثر عليه. وكومنتات بوستاتك وإعلاناتك على فيسبوك بيرد عليها كمان (لو فعّلت «نشاط المجتمع» وانت بتضيفنا على صفحتك)، ولو الكومنت عن السعر بيبعته في رسالة خاصة. كومنتات الإنستجرام لسه لأ، رسايله بس.',
          style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
    ];
  }

  // ---------- «ضيفنا على صفحتك» ----------
  Widget _easy(BuildContext context, Json mt) {
    final s = Sb.of(context);
    final e = mt.m('easy');
    final fbLinked = mt.m('fb').mOrNull('link') != null;
    final r = _ask(mt);
    final waiting = r != null && r.s('status') == 'pending', fold = fbLinked || waiting;
    final resend = r != null && r.s('status') != 'done';
    final showBody = e.b('open') && (!fold || stepsOpen);
    return Panel(
      icon: '🤝',
      title: 'الطريقة السهلة: ضيفنا على صفحتك',
      sub: fbLinked
          ? 'صفحتك مربوطة. الخطوات هنا لو حبيت تربط صفحة تانية.'
          : waiting
              ? 'من غير developers.facebook ولا أرقام. طلبك عندنا دلوقتي.'
              : 'من غير developers.facebook ولا أرقام: بتضيف حساب Sellybot على صفحتك بصلاحية الرسايل والكومنتات بس، وإحنا نربطها لك.',
      trailing: fold && e.b('open') ? TextButton(onPressed: () => setState(() => stepsOpen = !stepsOpen), child: Text(stepsOpen ? 'إخفاء' : 'الخطوات')) : null,
      children: [
        // 2027-01-01, the user: merchants try to link their personal profile; Meta links Pages only (the web's .mt-pg-only)
        if (!fbLinked && !waiting)
          Note('⚠️ لازم تكون صفحة فيسبوك (Page)، مش حسابك الشخصي. الربط مابيشتغلش مع البروفايل الشخصي، بيشتغل مع صفحة المتجر بس. لو معندكش صفحة، اعملها الأول من فيسبوك: ☰ ← الصفحات ← إنشاء صفحة.',
              color: s.warn),
        if (waiting)
          Note('⏳ طلبك وصلنا ${ago(r.s('updatedAt'))}. هنقبل الإضافة من فيسبوك ونربط صفحتك في أقرب وقت، وأول ما تتربط هتلاقيها في «صفحتك وحسابك».\n${r.s('pageUrl')}${r.s('igUser').isNotEmpty ? '  ·  @${r.s('igUser')}' : ''}',
              color: s.info),
        if (waiting)
          Wrap(spacing: 8, runSpacing: 8, children: [
            OutlinedButton(onPressed: () => setState(() => stepsOpen = true), child: const Text('تعديل الطلب')),
            BusyButton('إلغاء الطلب', ghost: true, danger: true, onPressed: () async {
              if (!await confirm(context, title: 'تلغي طلب الربط؟', body: 'لو ضفت حساب Sellybot على صفحتك، شيله من «الوصول إلى الصفحة».', ok: 'الغي الطلب', cancel: 'سيبه', danger: true)) return;
              await _post('easy-cancel', {}, 'الطلب اتلغى');
              if (mounted) {
                setState(() => stepsOpen = false);
                _fill(fresh ?? {});
              }
            }),
          ]),
        if (r != null && r.s('status') == 'problem')
          Note('⚠️ لسه مقدرناش نربط صفحتك: ${r.s('note')}\nاعمل اللي في الرسالة، وبعدين دوس «ابعت الطلب تاني» تحت.', color: s.warn),
        if (r != null && r.s('status') == 'done' && fbLinked)
          Note('✅ صفحتك اتربطت عن طريقنا. لو حبيت توقف المساعد: «إلغاء الربط» في «صفحتك وحسابك»، وشيل حساب Sellybot من «الوصول إلى الصفحة».', color: s.ok),
        if (showBody) ..._steps(context, e, resend),
      ],
    );
  }

  List<Widget> _steps(BuildContext context, Json e, bool resend) {
    final s = Sb.of(context);
    final en = lang == 'en';
    final agent = e.s('agentName');
    Widget agentRow() => Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          SelectableText(agent, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 15)),
          if (e.s('agentUrl').isNotEmpty) TextButton(onPressed: () => openUrl(context, e.s('agentUrl')), child: const Text('افتح الحساب واتأكد من الصورة ↗')),
        ]);
    final steps = en
        ? <(String, List<String>)>[
            ('1. افتح «Page access»', ['ادخل فيسبوك بحسابك الشخصي اللي أدمن على صفحة المتجر.', 'من تطبيق فيسبوك حوّل لصفحتك ← ☰ Menu (القائمة) ← Settings & privacy ← Settings ← Page access.', 'مش لاقيها؟ اكتب «Page access» في خانة البحث اللي فوق في الإعدادات.']),
            ('2. ضيف حسابنا بصلاحية الرسايل والكومنتات', ['Page access ← People with task access (مش «People with Facebook access» اللي فوقه) ← Add new.', 'اكتب الاسم ده في البحث واختاره:']),
            ('3. الإنستجرام (لو عايزه كمان)', ['حساب متجرك على الإنستجرام لازم يكون Professional (Business أو Creator) ومربوط بصفحتك.', 'لو مش مربوط بالصفحة: إعدادات الصفحة ← Linked accounts ← Instagram ← Connect.', 'ومن تطبيق إنستجرام: صفحتك الشخصية ← ☰ ← Messages and story replies ← Message controls ← تحت Connected tools: فعّل Allow access to messages.']),
            ('4. ابعتلنا لينك صفحتك', ['افتح صفحتك وانسخ اللينك من فوق (أو Share ← Copy link)، وحطه هنا تحت ودوس الزرار. أول ما نربطها هيوصلك واتساب، وهتلاقيها في كارت المسنجر تحت.']),
          ]
        : <(String, List<String>)>[
            ('1. افتح «الوصول إلى الصفحة»', ['ادخل فيسبوك بحسابك الشخصي اللي أدمن على صفحة المتجر.', 'من تطبيق فيسبوك حوّل لصفحتك ← ☰ (القائمة) ← الإعدادات والخصوصية ← الإعدادات ← الوصول إلى الصفحة.', 'مش لاقيها؟ اكتب «الوصول إلى الصفحة» في خانة البحث اللي فوق في الإعدادات. الأسامي ممكن تختلف كلمة حسب نسخة فيسبوك.']),
            ('2. ضيف حسابنا بصلاحية الرسايل والكومنتات', ['الوصول إلى الصفحة ← الأشخاص الذين لديهم حق الوصول إلى المهام (مش «الوصول إلى فيسبوك» اللي فوقه) ← إضافة جديد.', 'اكتب الاسم ده في البحث واختاره:']),
            ('3. الإنستجرام (لو عايزه كمان)', ['حساب متجرك على الإنستجرام لازم يكون احترافي (نشاط تجاري أو صانع محتوى) ومربوط بصفحتك.', 'لو مش مربوط بالصفحة: إعدادات الصفحة ← الحسابات المرتبطة ← Instagram ← ربط.', 'ومن تطبيق إنستجرام: صفحتك الشخصية ← ☰ ← الرسائل والردود على القصص ← عناصر التحكم في الرسائل ← تحت الأدوات المتصلة: فعّل السماح بالوصول إلى الرسائل.']),
            ('4. ابعتلنا لينك صفحتك', ['افتح صفحتك وانسخ اللينك من فوق (أو مشاركة ← نسخ الرابط)، وحطه هنا تحت ودوس الزرار. أول ما نربطها هيوصلك واتساب، وهتلاقيها في كارت المسنجر تحت.']),
          ];
    // why «نشاط المجتمع»: it is the comments permission (Meta: MODERATE to reply to comments as the Page), and Meta wants
    // MESSAGING + MODERATE from whoever answers the Page's messages too (Meta.cs)
    const why = 'ليه «نشاط المجتمع»؟ دي صلاحية الرد على الكومنتات اللي على بوستاتك وإعلاناتك. ومن غيرها فيسبوك مش بيبعتلنا رسايل صفحتك كمان، حتى لو «الرسائل» متفعّلة. ومش بتدينا صلاحية ننشر بوستات ولا نشوف إعلاناتك أو إحصائياتك.';
    final after2 = en
        ? ['فعّل المفتاحين «Messages and calls» و«Community activity» (الكومنتات) بس، وسيب Content وAds وInsights مقفولين.', why, '«Give access»، واكتب باسورد فيسبوك بتاعك للتأكيد. الباسورد بيتكتب عند فيسبوك عشان يتأكد إنه انت، ومش بيوصلنا.']
        : ['فعّل المفتاحين «الرسائل والمكالمات» و«نشاط المجتمع» (الكومنتات) بس، وسيب المحتوى والإعلانات والإحصائيات مقفولين.', why, '«منح حق الوصول»، واكتب باسورد فيسبوك بتاعك للتأكيد. الباسورد بيتكتب عند فيسبوك عشان يتأكد إنه انت، ومش بيوصلنا.'];
    return [
      Row(children: [
        Expanded(child: Text('فيسبوك عندك بأنهي لغة؟', style: TextStyle(color: s.muted))),
        Seg<String>(values: const ['ar', 'en'], selected: lang, label: (v) => v == 'ar' ? 'عربي' : 'English', onPick: (v) => setState(() => lang = v)),
      ]),
      for (var i = 0; i < steps.length; i++)
        Expand(
          title: steps[i].$1,
          open: i == 0,
          child: Directionality(
            textDirection: TextDirection.rtl,
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              for (final t in steps[i].$2) Padding(padding: const EdgeInsets.symmetric(vertical: 3), child: Text('• $t', style: const TextStyle(height: 1.55))),
              if (i == 1) ...[agentRow(), for (final t in after2) Padding(padding: const EdgeInsets.symmetric(vertical: 3), child: Text('• $t', style: const TextStyle(height: 1.55)))],
            ]),
          ),
        ),
      Field(page, 'لينك صفحتك على فيسبوك', hint: 'https://www.facebook.com/my.store', keyboard: TextInputType.url, dir: TextDirection.ltr),
      Field(ig, 'يوزر الإنستجرام (اختياري)', hint: '@my.store', dir: TextDirection.ltr),
      BusyButton(resend ? '✅ ابعت الطلب تاني' : '✅ ضفتكم، اربطوا صفحتي', expand: true, onPressed: () async {
        final p = page.text.trim();
        if (p.isEmpty) {
          toast(context, 'حط لينك صفحتك الأول: افتح صفحتك على فيسبوك وانسخ اللينك من فوق.', error: true);
          return;
        }
        try {
          final d = asJson(await Api.I.post('meta.ashx', {'pageUrl': p, 'igUser': ig.text.trim()}, q: {'action': 'easy'}));
          if (!mounted) return;
          setState(() {
            fresh = d;
            stepsOpen = false;
          });
          toast(this.context, '✅ طلبك وصلنا. هنربط صفحتك في أقرب وقت.');
        } catch (e) {
          if (mounted) toast(this.context, errText(e), error: true);
        }
      }),
      Note('🔒 آمن: مش بتدينا باسورد ولا أي أكواد. صلاحيتنا على رسايل صفحتك بس: مانقدرش ننشر ولا نمسح ولا نشوف إعلاناتك. وتقدر تشيلنا من «الوصول إلى الصفحة» في أي وقت بضغطة.', color: s.info),
    ];
  }

  // ---------- one channel ----------
  Widget _channel(BuildContext context, Json mt, String ch) {
    final s = Sb.of(context);
    final f = _mt[ch]!;
    final d = mt.m(ch);
    final l = d.mOrNull('link');
    final children = <Widget>[];
    if (l == null && d.ls('choices').isNotEmpty) {
      children.add(Text(f.pick, style: TextStyle(color: s.muted)));
      for (final c in d.ls('choices')) {
        children.add(CardBox(
          onTap: () => _post('pick', {'id': c.s('id')}, '✅ اتربط! المساعد هيرد على ${f.name} من دلوقتي.', ch: ch),
          child: Row(children: [Text(ch == 'fb' ? '📄' : '📸'), const SizedBox(width: 8), Expanded(child: Text(c.s('name'), style: const TextStyle(fontWeight: FontWeight.w600)))]),
        ));
      }
    } else if (l == null) {
      final e = mt.mOrNull('easy');
      final ask = e?.mOrNull('request');
      final asked = ask != null && ask.s('status') == 'pending' && (ch == 'fb' || ask.s('igUser').isNotEmpty);
      children.add(Note(
          asked
              ? '⏳ طلب الربط وصلنا، وهنربط ${ch == 'fb' ? 'صفحتك' : 'حسابك'} من عندنا. أول ما يتربط هيظهر هنا.'
              : e != null && e.b('open')
                  ? (ch == 'fb' ? 'لسه مش مربوطة. اربطها من «الربط»: بتضيفنا على صفحتك وتبعتلنا لينكها، وأول ما نربطها هتظهر هنا.' : 'لسه مش مربوط. اكتب يوزر الإنستجرام في طلب الربط في «الربط»، وأول ما نربطه هيظهر هنا.')
                  : '🚧 الربط بـ${f.name} هيتفتح قريب جدًا. أول ما يجهز هتلاقي خطواته هنا.',
          color: s.info));
      if (!asked && e != null && e.b('open')) {
        children.add(Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: () => pfGo(context, 'link'), child: Text(ch == 'fb' ? '🔗 اربط صفحتك' : '🔗 ضيف الإنستجرام'))));
      }
    } else {
      final stats = <String>[if (l.s('lastAt').isNotEmpty) 'آخر رد: ${ago(l.s('lastAt'))}', d.i('chats7d') > 0 ? '${fmt(d.i('chats7d'))} زبون كلّموك آخر 7 أيام' : 'لسه محدش كلّمك من ساعة الربط'];
      children.addAll([
        Wrap(spacing: 8, runSpacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
          Pill(l.b('enabled') ? '✅ مربوط' : '⏸️ متوقف', color: l.b('enabled') ? s.ok : s.warn),
          Text(l.s('name', l.s('id')), style: const TextStyle(fontWeight: FontWeight.w700)),
        ]),
        if (l.s('status').isNotEmpty) Note(l.s('status'), color: s.warn),
        if (!d.b('allowed'))
          Note('🔒 باقتك مش فيها المساعد على ${f.name}، فهو مش بيرد هناك.', color: s.warn, action: noSales ? null : TextButton(onPressed: () => goTo(context, '/m/plan'), child: const Text('شوف الباقات'))),
        SwitchRow(
          title: f.on,
          sub: 'اقفله لو عايز ترد بنفسك على كل الرسايل لفترة. الرسايل بتتسجل برضه، فلما ترجّعه يفهم المحادثة.',
          value: l.b('enabled'),
          onChanged: (v) => _post('enable', {'enabled': v}, v ? 'المساعد رجع يرد على ${f.name} ✅' : 'المساعد وقف على ${f.name}', ch: ch),
        ),
        Text(stats.join(' · '), style: TextStyle(color: s.muted, fontSize: 13)),
        // everyone who wrote to the Page before linking: in «زبايني» and «ابعت عرض» (MetaPull.cs; the web's L.pull line)
        if (ch == 'fb' && l.mOrNull('pull') != null) Builder(builder: (context) {
          final p = l.m('pull');
          final t = p.i('count') > 0
              ? '👥 ${fmt(p.i('count'))} زبون كلّموا صفحتك على الماسنجر${p.b('pulling') ? ' لحد دلوقتي، وبنكمّل سحب الباقي…' : '، في «زبايني» وتقدر تبعتلهم عرض'}'
                  '${p.i('now') > 0 ? ' (${fmt(p.i('now'))} منهم كتبولك آخر 24 ساعة: العرض يوصلهم دلوقتي)' : ''}'
              : p.b('pulling') ? '🔄 بنسحب الزباين اللي كلّموا صفحتك قبل كده…' : '👥 لسه مفيش زباين من الماسنجر.';
          return Text('$t${p.s('note').isNotEmpty ? ' · ⚠️ ${p.s('note')}' : ''}', style: TextStyle(color: s.muted, fontSize: 13, height: 1.5));
        }),
        Wrap(spacing: 8, runSpacing: 8, children: [
          if (ch == 'fb' && l.mOrNull('pull') != null && !l.m('pull').b('pulling'))
            BusyButton('🔄 اسحب زباين الصفحة تاني', ghost: true, onPressed: () => _post('pull', {}, 'بنسحبهم دلوقتي، وهيظهروا في «زبايني» ✅', ch: ch)),
          if (ch == 'fb' && l.mOrNull('pull') != null && l.m('pull').i('count') > 0)
            OutlinedButton(onPressed: () => goTo(context, '/m/crm'), child: const Text('👥 شوفهم في «زبايني»')),
          if (l.s('chatUrl').isNotEmpty) OutlinedButton(onPressed: () => openUrl(context, l.s('chatUrl')), child: Text(f.tryIt)),
          if (!l.b('subscribed')) BusyButton('🔄 جدّد الربط', ghost: true, onPressed: () => _post('resubscribe', {}, '✅ اتجدد', ch: ch)),
          BusyButton('إلغاء الربط', ghost: true, danger: true, onPressed: () async {
            if (!await confirm(context, title: 'تلغي الربط؟', body: 'المساعد هيبطّل يرد على ${f.name}. تقدر تربط تاني في أي وقت.', ok: 'الغي الربط', cancel: 'سيبه', danger: true)) return;
            await _post('unlink', {}, 'الربط اتلغى', ch: ch);
          }),
        ]),
      ]);
    }
    return Panel(icon: f.icon, title: f.title, sub: f.sub, children: children);
  }
}
