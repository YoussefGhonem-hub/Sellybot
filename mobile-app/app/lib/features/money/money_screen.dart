// Phase 8: «💰 المكسب والتكلفة», GET superadmin.ashx?action=money (Finance.Report), the same numbers as admin.html's money page:
//   - the 8 KPIs (renderMoney)
//   - «🔋 رصيد Claude» with POST money-settings {balanceUsd} and the sum under it
//   - «💡 حاجات تاخد بالك منها» and «🧮 الحاسبة», worked out here exactly like the page's JS (renderMoney, fnPreset, fnCalc)
//   - each plan and each store as cards (the web's two wide tables); the stores 10 a page from the server, sorted (fnSort) and
//     searched there (?page=&f=cost|margin|use&q=, sent with money-settings too); another page or a search loads only the stores
//     again (fnStoresLoad). «🔥 قربوا يخلّصوا» and «⚠️ بيكلّفوك أكتر» come counted over every store (hot / lose {n, names}).
//   - «📅 آخر ٦ شهور», with the rent the server returns and the page doesn't show
//   - «⚙️ مصاريفك التانية» (money-settings {waCostEgp, fixedEgp, bufferPct})
// money-settings answers with the whole report, so the page redraws from it. No screenshots of this screen on Android.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/lock.dart';
import '../../ui/charts.dart';
import '../../ui/kit.dart';
import '../shops/page_top.dart';
import '../wa/widgets.dart' show PageNav;
import 'widgets.dart';

class MoneyScreen extends StatefulWidget {
  const MoneyScreen({super.key});
  @override
  State<MoneyScreen> createState() => _MoneyScreenState();
}

class _MoneyScreenState extends State<MoneyScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  /// the report on the screen: the last `money`, or what `money-settings` sent back
  Json? d;

  // «🔋 رصيد Claude» and «⚙️ مصاريفك التانية»
  final balC = TextEditingController(), waCostC = TextEditingController(), fixedC = TextEditingController(), bufC = TextEditingController();

  // «🧮 الحاسبة»: the preset, stores per plan (by plan id), trial, WhatsApp, the usage slider
  String preset = 'now';
  final counts = <int, TextEditingController>{};
  final trialC = TextEditingController(), waC = TextEditingController();
  double util = 50, utilStart = 50;
  bool utilFromStores = false;

  // «🏪 المتاجر»: the sort, page and search sent with every call (the web's fn.sort / fn.page / #fnQ)
  String sort = 'cost', sq = '';
  int spage = 1, seq = 0;
  bool listing = false;
  final storesKey = GlobalKey();

  Map<String, String> get _qs => {'page': '$spage', 'f': sort, if (sq.trim().isNotEmpty) 'q': sq.trim()};

  @override
  void initState() {
    super.initState();
    AppLock.secure(true);
  }

  @override
  void dispose() {
    AppLock.secure(false);
    for (final c in [balC, waCostC, fixedC, bufC, trialC, waC, ...counts.values]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<Json> _load() async {
    final o = await Api.I.sa('money', q: _qs);
    _show(o, fresh: true);
    return o;
  }

  /// another page / sort / search of the stores: only they change (fnStoresLoad); a new page brings the list's top back into view
  /// when it is above the screen
  Future<void> _storesLoad({bool top = false}) async {
    final my = ++seq;
    setState(() => listing = true);
    try {
      final r = await Api.I.sa('money', q: _qs);
      if (!mounted || my != seq || d == null) return;
      setState(() {
        d = {...d!, for (final k in const ['stores', 'storesPage', 'storesPages', 'storesTotal', 'storesAll', 'storesF', 'storesQ']) k: r[k]};
        spage = r.i('storesPage', 1);
        listing = false;
      });
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() => listing = false);
      toast(context, errText(e), error: true);
      return;
    }
    if (top) pageTop(storesKey);
  }

  /// renderMoney(fresh): the fields take the saved settings; a fresh report also empties the balance field and starts the
  /// calculator again from «الوضع الحالي» (after «⚙️» it keeps what was typed in it)
  void _show(Json o, {required bool fresh}) {
    d = o;
    spage = o.i('storesPage', 1);
    final st = o.m('settings');
    if (fresh) balC.text = '';
    waCostC.text = plainNum(st.n('waCostEgp'));
    fixedC.text = plainNum(st.n('fixedEgp'));
    bufC.text = plainNum(st.n('bufferPct'));
    if (fresh) _preset('now');
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'المكسب والتكلفة',
      body: LoadView<Json>(
        key: key,
        load: _load,
        builder: (context, data, reload) {
          final o = d ?? data;
          // one long column (not a lazy list), so the calculator's fields and the open parts stay as they are while scrolling
          return SingleChildScrollView(
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsets.fromLTRB(16, 8, 16, 96),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              KpiGrid(_kpis(context, o)),
              const SizedBox(height: 12),
              _claude(context, o),
              const SizedBox(height: 12),
              _tips(context, o),
              const SizedBox(height: 12),
              _calc(context, o),
              const SizedBox(height: 12),
              _plans(context, o),
              const SizedBox(height: 12),
              _stores(context, o),
              const SizedBox(height: 12),
              _history(context, o),
              const SizedBox(height: 12),
              _settings(context, o),
            ]),
          );
        },
      ),
    );
  }

  // ---------- the 8 KPIs ----------
  List<Widget> _kpis(BuildContext context, Json o) {
    final s = Sb.of(context);
    final n = o.m('now'), m = o.m('mrr'), cl = o.m('claude'), st = o.m('settings'), k = n.m('byKind');
    final hasRem = cl.has('remaining'), hasRun = cl.has('runway');
    final split = 'باقات ${money(k.n('plan') + k.n('upgrade'))} · رسايل إضافية ${money(k.n('topup'))} · واتساب ${money(k.n('wa'))}'
        '${k.n('council') != 0 ? ' · فكّر معانا ${money(k.n('council'))}' : ''}${k.n('shop') != 0 ? ' · إيجار ${money(k.n('shop'))}' : ''}';
    return [
      MoneyKpi(icon: '💰', label: 'الإيرادات الشهر ده', value: money(n.n('revenue')), sub: split, color: s.brand),
      MoneyKpi(icon: '🤖', label: 'تكلفة Claude الشهر ده', value: egp2(n.n('claudeEgp')), sub: '≈ ${usd(n.n('claudeUsd'))} · آخر الشهر حوالي ${money(n.n('claudeProjEgp'))}'),
      MoneyKpi(icon: '📈', label: 'صافي الربح الشهر ده', value: money(n.n('profit')), sub: 'الإيرادات − Claude − الواتساب − المصاريف الثابتة', color: n.n('profit') >= 0 ? s.ok : s.err),
      MoneyKpi(icon: '🔁', label: 'الدخل الشهري الثابت', value: money(m.n('total')), sub: '${fmt(m.i('stores'))} اشتراك شغال + ${fmt(m.i('waStores'))} واتساب، لو كله جدد'),
      MoneyKpi(
        icon: '🔋',
        label: 'رصيد Claude اللي فاضل',
        value: hasRem ? usd(cl.n('remaining')) : '—',
        sub: !hasRem ? 'اكتب رصيدك في كارت «رصيد Claude»' : !hasRun ? 'لسه مفيش استهلاك' : 'يكفي حوالي ${fmt(cl.n('runway'))} يوم',
        color: hasRun && cl.n('runway') < 7 ? s.err : null,
      ),
      MoneyKpi(icon: '⚡', label: 'اشحن Claude بـ', value: usd(cl.n('suggest'), 0), sub: cl.n('suggest') > 0 ? 'يكفيك ٣٠ يوم + ${pct(st.n('bufferPct'))} احتياطي' : 'رصيدك مكفّيك ٣٠ يوم 👌'),
      MoneyKpi(icon: '💬', label: 'تكلفة الرد الواحد', value: '${fmt(o.n('msgCost'), 3)} ج.م', sub: 'كل ١٠٠٠ رد ≈ ${money(o.n('msgCost') * 1000)}'),
      MoneyKpi(
        icon: '📊',
        label: 'هامش الربح الشهري',
        value: pct(m.n('total') > 0 ? jsRound(m.n('profit') * 100 / m.n('total')) : 0),
        sub: 'صافي ${money(m.n('profit'))} في الشهر على الاشتراكات الحالية',
        color: m.n('profit') >= 0 ? s.ok : s.err,
      ),
    ];
  }

  // ---------- «🔋 رصيد Claude» ----------
  static String modelName(String id) {
    final m = RegExp(r'^claude-(haiku|sonnet|opus|fable)-(\d+)-(\d+)$').firstMatch(id);
    if (m == null) return id;
    final w = m[1]!;
    return 'Claude ${w[0].toUpperCase()}${w.substring(1)} ${m[2]}.${m[3]}';
  }

  Widget _claude(BuildContext context, Json o) {
    final s = Sb.of(context);
    final cl = o.m('claude'), st = o.m('settings'), rate = o.n('usdRate');
    final model = o.s('model');
    final haiku = model == 'claude-haiku-5-5';
    final buf = st.n('bufferPct');
    final run = cl.has('runway') ? cl.n('runway') : null;
    final runDate = run == null ? null : DateTime.now().add(Duration(milliseconds: (run * 86400000).round())).toIso8601String();
    final suggest = cl.n('suggest');
    final modelLine = 'المساعد شغال بـ ${modelName(model)}'
        '${haiku ? ': ٠٫١٠\$ لكل مليون توكن داخل، و٠٫٥٠\$ للخارج، والكاش بـ ٠٫٠١\$.' : '. التكلفة هنا محسوبة بأسعار Claude Haiku 5.5، فراجعها مع سعر الموديل ده.'}'
        ' الدولار بـ ${fmt(rate, 2)} ج.م.';
    final hint = st.has('balanceUsd') && st.s('balanceAt').isNotEmpty
        ? 'آخر مرة كتبته: ${usd(st.n('balanceUsd'))} · ${date(st.s('balanceAt'))}. من ساعتها بنطرح منه اللي بيتصرف أول بأول، فاكتبه تاني بعد ما تشحن.'
        : 'هتلاقيه في console.anthropic.com ← Billing. بعد ما تحفظه، بنطرح منه اللي بيتصرف أول بأول.';
    return Expand(
      title: '🔋 رصيد Claude: تشحن بكام؟',
      sub: suggest > 0 ? 'اشحن دلوقتي بـ ${usd(suggest, 0)}' : 'مش محتاج تشحن دلوقتي 👌',
      open: true,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(modelLine, style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        const SizedBox(height: 12),
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Field(balC, 'رصيدك الحالي في Claude بالدولار', hint: 'مثلًا 25', keyboard: const TextInputType.numberWithOptions(decimal: true), dir: TextDirection.ltr),
          ),
          const SizedBox(width: 8),
          BusyButton('حفظ', onPressed: _saveBalance),
        ]),
        const SizedBox(height: 6),
        Text(hint, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
        const SizedBox(height: 12),
        CalcBox([
          CalcRow('بتصرف في اليوم', value: usd(cl.n('perDay'), 3), small: '≈ ${egp2(cl.n('perDay') * rate)}'),
          CalcRow('رصيدك اللي فاضل', value: cl.has('remaining') ? usd(cl.n('remaining')) : '—'),
          if (run != null) CalcRow('هيخلص بعد', value: '${fmt(run)} يوم', small: '(${date(runDate)})', bad: run < 7, good: run >= 7),
          CalcRow('محتاج لـ ٣٠ يوم', value: usd(cl.n('next30')), small: '+ ${pct(buf)} = ${usd(cl.n('next30Buf'))}'),
          CalcRow('أقصى حاجة ممكن الشهر يكلّفها', labelSmall: '(لو كل متجر خلّص رصيد باقته)', value: usd(cl.n('worst'))),
          CalcRow(suggest > 0 ? 'اشحن دلوقتي بـ' : 'مش محتاج تشحن دلوقتي', value: suggest > 0 ? usd(suggest, 0) : '👌', big: true, good: suggest <= 0),
        ]),
      ]),
    );
  }

  Future<void> _saveBalance() async {
    final t = balC.text.trim();
    final v = t.isEmpty ? null : readNumber(t);
    if (t.isNotEmpty && (v == null || v < 0)) {
      toast(context, 'اكتب الرصيد بالدولار، أرقام بس.', error: true);
      return;
    }
    final r = await Api.I.sa('money-settings', body: {'balanceUsd': v == null ? '' : plainNum(v)}, q: _qs);
    if (!mounted) return;
    setState(() => _show(r, fresh: true));
    toast(context, v != null ? '✅ اتحفظ الرصيد' : 'اتمسح الرصيد');
  }

  // ---------- «💡 حاجات تاخد بالك منها» (the page's tips, the same rules) ----------
  /// {n, names (the first 3)} → «أ، ب، ج و٥ تاني»
  static String _names(Json h) {
    final n = h.ss('names').take(3).join('، '), all = h.i('n');
    return all > 3 ? '$n و${fmt(all - 3)} تاني' : n;
  }

  /// (icon, title, line, opens the plan requests)
  static List<(String, String, String, bool)> tipsOf(Json o) {
    final tips = <(String, String, String, bool)>[];
    final cl = o.m('claude'), n = o.m('now'), hot = o.m('hot'), lose = o.m('lose');
    if (!cl.has('remaining')) {
      tips.add(('🔋', 'اكتب رصيد Claude الحالي', 'عشان نقولك هيكفيك كام يوم بالظبط وتشحن بكام.', false));
    } else if (cl.has('runway') && cl.n('runway') < 7) {
      tips.insert(0, ('🚨', 'رصيد Claude هيخلص خلال ${fmt(cl.n('runway'))} يوم', 'اشحن بـ ${usd(cl.n('suggest'), 0)} دلوقتي عشان المساعد مايقفش عند التجار.', false));
    }
    if (hot.i('n') > 0) tips.add(('🔥', '${fmt(hot.i('n'))} متجر قربوا يخلّصوا رصيدهم', 'اعرض عليهم رسايل إضافية: ${_names(hot)}.', false));
    if (lose.i('n') > 0) tips.add(('⚠️', '${fmt(lose.i('n'))} متجر بيكلّفوك أكتر من اللي بيدفعوه', '${_names(lose)}. شوف باقتهم أو اعرض عليهم ترقية.', false));
    final t = o.m('trial');
    if (t.i('live') > 0 || t.n('cost') > 0) {
      tips.add((
        '🧪',
        '${fmt(t.i('live'))} متجر بيجرّبوا دلوقتي',
        'التجربة كلّفت ${money(t.n('cost'))} الشهر ده${t.i('avgMsgs') > 0 ? ' (حوالي ${fmt(t.i('avgMsgs'))} رد للمتجر)' : ''}.'
            '${t.i('signups90') > 0 ? ' من اللي سجّلوا آخر ٩٠ يوم، ${pct(jsRound(t.i('converted90') * 100 / t.i('signups90')))} اشتركوا (${fmt(t.i('converted90'))} من ${fmt(t.i('signups90'))}).' : ''}',
        false
      ));
    }
    final rn = o.m('renewals');
    if (rn.i('in7') > 0) {
      tips.add((
        '⏳',
        '${fmt(rn.i('in7'))} اشتراك هيخلص خلال ٧ أيام',
        'بحوالي ${money(rn.n('in7Egp'))} في الشهر. كلّمهم يجددوا.${rn.i('in30') > rn.i('in7') ? ' وخلال ٣٠ يوم: ${fmt(rn.i('in30'))} اشتراك بـ ${money(rn.n('in30Egp'))}.' : ''}',
        false
      ));
    } else if (rn.i('in30') > 0) {
      tips.add(('⏳', '${fmt(rn.i('in30'))} اشتراك هيخلص خلال ٣٠ يوم', 'بحوالي ${money(rn.n('in30Egp'))} في الشهر.', false));
    }
    if (rn.i('churned') > 0) tips.add(('📉', '${fmt(rn.i('churned'))} اشتراك خلص آخر ٣٠ يوم ومتجددش', 'كانوا بيدفعوا حوالي ${money(rn.n('churnedEgp'))} في الشهر. كلّمهم واعرف السبب.', false));
    final pd = o.m('pending');
    if (pd.i('count') > 0) tips.add(('📥', '${fmt(pd.i('count'))} طلب مستني موافقتك', 'بـ ${money(pd.n('egp'))}. من «طلبات الاشتراك».', true));
    if (n.n('cacheShare') > 0) tips.add(('🧊', 'الكاش وفّرلك ${usd(n.n('cacheSavedUsd'))} الشهر ده', '${pct(n.n('cacheShare'), 1)} من الكلام اللي Claude قراه جه من الكاش بعُشر السعر.', false));
    final ch = n.m('channels');
    if (n.i('messages') > 0) {
      tips.add((
        '📨',
        'الردود الشهر ده بتيجي منين',
        'الموقع ${fmt(ch.i('site'))} · واتساب ${fmt(ch.i('wa'))} · مسنجر ${fmt(ch.i('fb'))} · إنستجرام ${fmt(ch.i('ig'))}${ch.i('tg') > 0 ? ' · تيليجرام ${fmt(ch.i('tg'))}' : ''} (تقريبًا).',
        false
      ));
    }
    if (n.n('claudeEgp') > 0) {
      tips.add(('🧾', 'تكلفة Claude الشهر ده راحت فين', 'المشتركين ${money(n.n('costPaid'))} · التجربة ${money(n.n('costTrial'))} · Sellybot نفسه (سيلّي ومتاجر الإدارة) ${money(n.n('costOwn'))}.', false));
    }
    return tips;
  }

  Widget _tips(BuildContext context, Json o) {
    final s = Sb.of(context);
    final tips = tipsOf(o);
    return Expand(
      title: '💡 حاجات تاخد بالك منها',
      sub: tips.isEmpty ? null : '${fmt(tips.length)} حاجة',
      open: true,
      child: tips.isEmpty
          ? const EmptyState('لسه مفيش داتا كفاية', icon: '🌱')
          : Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              for (final t in tips)
                InkWell(
                  borderRadius: BorderRadius.circular(12),
                  onTap: t.$4 ? () => context.go('/inbox?tab=requests') : null,
                  child: Padding(
                    padding: const EdgeInsets.symmetric(vertical: 7),
                    child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Container(
                        width: 36,
                        height: 36,
                        alignment: Alignment.center,
                        decoration: BoxDecoration(color: s.soft, shape: BoxShape.circle, border: Border.all(color: s.line)),
                        child: Text(t.$1, style: const TextStyle(fontSize: 17)),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text(t.$2, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14.5, height: 1.4)),
                          Text(t.$3, style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
                        ]),
                      ),
                      if (t.$4) Icon(Icons.chevron_left_rounded, color: s.muted),
                    ]),
                  ),
                ),
            ]),
    );
  }

  // ---------- «🧮 الحاسبة» (fnPreset + fnCalc) ----------
  void _preset(String which) {
    final o = d!;
    final plans = o.ls('plans');
    final cur = plans.fold<int>(0, (a, p) => a + p.i('stores'));
    preset = which;
    List<int> n;
    if (which == 'now') {
      n = [for (final p in plans) p.i('stores')];
    } else {
      // «100» and «1000» share the stores out like the stores now (evenly when there are none), the leftovers to the biggest fractions
      final big = int.parse(which);
      final w = [for (final p in plans) cur > 0 ? p.i('stores') / cur : 1 / plans.length];
      n = [for (final x in w) (big * x).floor()];
      final rest = big - n.fold<int>(0, (a, b) => a + b);
      final order = stableSorted([for (var i = 0; i < w.length; i++) (big * w[i] - (big * w[i]).floor(), i)], (a, b) => b.$1.compareTo(a.$1));
      for (var i = 0; i < rest && order.isNotEmpty; i++) {
        n[order[i % order.length].$2]++;
      }
    }
    // the usage everyone has now (the plans' average, projected to the month's end), else half
    final used = plans.where((p) => p.i('stores') > 0 && p.has('usePct')).toList();
    var u = used.isNotEmpty ? used.fold<double>(0, (a, p) => a + p.n('usePct') * p.i('stores')) / used.fold<int>(0, (a, p) => a + p.i('stores')) : 50.0;
    u = (jsRound(u / 5) * 5).clamp(5, 100).toDouble();
    final waStores = o.m('mrr').i('waStores');
    final wa = which == 'now' ? waStores : cur > 0 ? jsRound(int.parse(which) * waStores / cur) : 0;
    final trial = which == 'now' ? o.m('trial').i('live') : 0;
    for (var i = 0; i < plans.length; i++) {
      (counts[plans[i].i('id')] ??= TextEditingController()).text = '${n[i]}';
    }
    trialC.text = '$trial';
    waC.text = '$wa';
    util = u;
    utilStart = u;
    utilFromStores = used.isNotEmpty;
  }

  /// Math.max(0, Math.floor(+field || 0)), reading Arabic digits too
  static int _count(TextEditingController? c) {
    final v = c == null ? null : readNumber(c.text);
    return v == null || v.isNaN || v <= 0 ? 0 : v.floor();
  }

  Widget _calc(BuildContext context, Json o) {
    final s = Sb.of(context);
    final plans = o.ls('plans'), st = o.m('settings');
    final rate = o.n('usdRate'), u = util / 100, perMsgUsd = rate > 0 ? o.n('msgCost') / rate : 0.0;
    final free = o.i('freeMessages'), buf = st.n('bufferPct');
    var stores = 0;
    double planRev = 0, expUsd = 0, maxUsd = 0;
    for (final p in plans) {
      final k = _count(counts[p.i('id')]);
      stores += k;
      planRev += k * p.n('price');
      expUsd += k * p.n('usdBudget') * u;
      maxUsd += k * p.n('usdBudget');
    }
    final trial = _count(trialC), wa = _count(waC);
    final avg = o.m('trial').i('avgMsgs');
    final trialMsgs = (avg > 0 ? avg : 150) < free ? (avg > 0 ? avg : 150) : free;
    final trialUsd = trial * trialMsgs * perMsgUsd, trialMax = trial * free * perMsgUsd;
    final waRev = wa * o.n('waPrice'), waCost = wa * st.n('waCostEgp'), fixed = st.n('fixedEgp'), rev = planRev + waRev;
    expUsd += trialUsd;
    maxUsd += trialMax;
    final profit = rev - expUsd * rate - waCost - fixed, worst = rev - maxUsd * rate - waCost - fixed, charge = expUsd * (1 + buf / 100);
    final perStore = stores > 0 ? (planRev - (expUsd - trialUsd) * rate) / stores : 0.0;
    final even = fixed > 0 && perStore > 0 ? ((fixed + trialUsd * rate) / perStore).ceil() : null;

    Widget input(String label, String small, TextEditingController c) => Container(
          padding: const EdgeInsets.fromLTRB(10, 8, 10, 8),
          decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
          child: Row(children: [
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(label, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14)),
                Text(small, style: TextStyle(color: s.muted, fontSize: 12, height: 1.4)),
              ]),
            ),
            const SizedBox(width: 10),
            SizedBox(
              width: 84,
              child: TextField(controller: c, keyboardType: TextInputType.number, textAlign: TextAlign.center, onChanged: (_) => setState(() {})),
            ),
          ]),
        );

    const presets = ['now', '3', '100', '1000'];
    const presetNames = {'now': 'الوضع الحالي', '3': '٣ متاجر', '100': '١٠٠ متجر', '1000': '١٠٠٠ متجر'};
    return Expand(
      title: '🧮 الحاسبة: لو عندك كذا متجر',
      sub: 'هتكسب كام وتصرف كام وتشحن Claude بكام في الشهر',
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SegChips<String>(values: presets, selected: preset, label: (v) => presetNames[v]!, onSelect: (v) => setState(() => _preset(v))),
        const SizedBox(height: 8),
        Text('اكتب عدد المتاجر في كل باقة، والحاسبة تقولك هتكسب كام وتصرف كام وتشحن Claude بكام في الشهر. «١٠٠» و«١٠٠٠» بيوزّعوا المتاجر على الباقات بنفس نسبة متاجرك دلوقتي.',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        const SizedBox(height: 10),
        for (final p in plans) ...[
          input(p.s('name'), '${money(p.n('price'))} في الشهر · رصيد ${usd(p.n('usdBudget'))} ≈ ${fmt(p.n('msgs'))} رد', counts[p.i('id')] ??= TextEditingController(text: '0')),
          const SizedBox(height: 8),
        ],
        input('متاجر بتجرّب', 'تجربة مجانية: لحد ${fmt(free)} رد، بتكلّفك من غير ما تدفع', trialC),
        const SizedBox(height: 8),
        input('مشتركين في الواتساب', '${money(o.n('waPrice'))} في الشهر للرقم', waC),
        const SizedBox(height: 8),
        Container(
          padding: const EdgeInsets.fromLTRB(10, 10, 10, 8),
          decoration: BoxDecoration(borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Text.rich(
                TextSpan(children: [
                  const TextSpan(text: 'كل متجر بيستهلك '),
                  TextSpan(text: pct(util), style: TextStyle(color: s.brand, fontWeight: FontWeight.w700)),
                  const TextSpan(text: ' من رصيد Claude بتاع باقته'),
                ]),
                style: const TextStyle(fontSize: 14)),
            Slider(value: util.clamp(5, 100).toDouble(), min: 5, max: 100, divisions: 19, label: pct(util), onChanged: (v) => setState(() => util = v)),
            Text('${utilFromStores ? 'متاجرك دلوقتي بيستهلكوا حوالي ${pct(utilStart)} لو كمّلوا كده لآخر الشهر.' : 'مفيش استهلاك كفاية لسه، فبدأنا من ${pct(50)}.'} ${pct(100)} = أسوأ حالة.',
                style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
          ]),
        ),
        const SizedBox(height: 12),
        CalcBox([
          CalcRow('متاجر مشتركة', value: fmt(stores), small: trial > 0 ? '+ ${fmt(trial)} بتجرّب' : null),
          CalcRow('الإيرادات في الشهر', value: money(rev), small: waRev != 0 ? '(واتساب ${money(waRev)})' : null),
          CalcRow('تكلفة Claude المتوقعة', value: usd(expUsd), small: '≈ ${money(expUsd * rate)}'),
          if (waCost != 0) CalcRow('أرقام الواتساب', value: money(waCost)),
          if (fixed != 0) CalcRow('مصاريف ثابتة', value: money(fixed)),
          CalcRow('صافي الربح المتوقع', value: money(profit), small: rev > 0 ? '(${pct(jsRound(profit * 100 / rev))})' : null, big: true, good: profit >= 0, bad: profit < 0),
          CalcRow('أسوأ حالة', labelSmall: '(كل متجر خلّص رصيده)', value: money(worst), small: 'Claude ${usd(maxUsd, 0)}', bad: worst < 0),
          CalcRow('اشحن Claude كل شهر بحوالي', value: usd((charge / 5).ceil() * 5, 0), big: true),
          CalcRow.note(TextSpan(text: 'ده المتوقع + ${pct(buf)} احتياطي. وعشان تبقى في أمان حتى في أسوأ حالة: ${usd((maxUsd / 5).ceil() * 5, 0)}.')),
          if (even != null)
            CalcRow.note(TextSpan(style: TextStyle(color: s.ink, fontSize: 13.5), children: [
              const TextSpan(text: 'محتاج حوالي '),
              TextSpan(text: fmt(even), style: const TextStyle(fontWeight: FontWeight.w700)),
              TextSpan(text: ' متجر مشترك عشان تغطي مصاريفك الثابتة${trial > 0 ? ' والتجربة' : ''}'),
            ])),
        ]),
      ]),
    );
  }

  // ---------- «💎 كل باقة بتكسّبك كام» ----------
  Widget _plans(BuildContext context, Json o) {
    final s = Sb.of(context);
    final plans = o.ls('plans');
    return Expand(
      title: '💎 كل باقة بتكسّبك كام',
      sub: 'في الشهر لكل متجر',
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('في الشهر لكل متجر. «أسوأ حالة» = المتجر خلّص رصيد Claude بتاع باقته كله.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        const SizedBox(height: 10),
        if (plans.isEmpty) const EmptyState('مفيش باقات', icon: '💎'),
        for (final p in plans) ...[
          CardBox(
            color: s.soft,
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Row(children: [
                Expanded(child: Text(p.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5))),
                Pill('${fmt(p.i('stores'))} متجر عليها', color: p.i('stores') > 0 ? s.brand : null),
              ]),
              const SizedBox(height: 10),
              StatGrid([
                ('السعر في الشهر', StatGrid.v(money(p.n('price')))),
                ('رصيد Claude', StatGrid.v('${usd(p.n('usdBudget'))} ≈ ${money(p.n('maxCost'))}')),
                ('≈ ردود', StatGrid.v(fmt(p.n('msgs')))),
                ('بيستهلكوا', StatGrid.v(p.has('usePct') ? '${pct(p.n('usePct'))}${p.has('lastPct') ? ' (الشهر اللي فات ${pct(p.n('lastPct'))})' : ''}' : '—')),
                ('تكلفة المتجر', StatGrid.v(p.i('stores') > 0 ? money(p.n('avgCost')) : '—')),
                ('مكسب المتجر', p.has('marginExp') ? signedText(context, p.n('marginExp')) : StatGrid.v('—')),
                ('أسوأ حالة', signedText(context, p.n('marginMin'))),
              ]),
            ]),
          ),
          const SizedBox(height: 10),
        ],
      ]),
    );
  }

  // ---------- «🏪 المتاجر: مين بيكسّبك ومين بيكلّفك» (renderFnStores) ----------
  Widget _stores(BuildContext context, Json o) {
    final s = Sb.of(context);
    final list = o.ls('stores'), allN = o.i('storesAll');
    const sorts = ['cost', 'margin', 'use'];
    const sortNames = {'cost': 'الأكتر تكلفة', 'margin': 'الأقل مكسب', 'use': 'قرب يخلّص رصيده'};
    return Expand(
      key: storesKey,
      title: '🏪 المتاجر: مين بيكسّبك ومين بيكلّفك',
      sub: allN == 0 ? 'الشهر ده' : 'الشهر ده · ${fmt(allN)} متجر',
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SegChips<String>(
          values: sorts,
          selected: sort,
          label: (v) => sortNames[v]!,
          onSelect: (v) {
            if (v == sort) return;
            sort = v;
            spage = 1;
            _storesLoad();
          },
        ),
        const SizedBox(height: 8),
        SearchBox(
          hint: 'اسم المتجر أو لينكه',
          initial: sq,
          delay: const Duration(milliseconds: 350),
          onChanged: (v) {
            sq = v;
            spage = 1;
            _storesLoad();
          },
        ),
        SizedBox(height: 3, child: listing ? const LinearProgressIndicator(minHeight: 2) : null),
        const SizedBox(height: 8),
        Text('الشهر ده. «آخر الشهر» = لو كمّل بنفس الاستهلاك. «بيدفع» = اشتراكه في الشهر + الواتساب.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        const SizedBox(height: 10),
        if (list.isEmpty) EmptyState(sq.trim().isNotEmpty ? 'مفيش متاجر مطابقة للبحث' : 'لسه مفيش متاجر بتستهلك أو بتدفع الشهر ده', icon: '🌱'),
        for (final x in list) ...[_storeCard(context, x), const SizedBox(height: 10)],
        PageNav(
          page: o.i('storesPage', 1),
          pages: o.i('storesPages', 1),
          total: o.i('storesTotal'),
          say: (k) => '${fmt(k)} متجر',
          onGo: (p) {
            spage = p;
            _storesLoad(top: true);
          },
        ),
      ]),
    );
  }

  Widget _storeCard(BuildContext context, Json x) {
    final s = Sb.of(context);
    final use = x.has('usePct') ? x.n('usePct') : null;
    return CardBox(
      color: s.soft,
      onTap: () => context.push('/stores/${x.i('id')}?tab=usage'),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Wrap(spacing: 6, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                Text(x.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                if (x.b('own')) const Pill('Sellybot') else if (x.b('trial')) const Pill('تجربة'),
                if (x.b('wa')) const Pill('واتساب'),
              ]),
              Text(x.s('slug'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
          ),
          const SizedBox(width: 8),
          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
            x.has('margin') ? signedText(context, x.n('margin'), size: 15.5) : Text('—', style: TextStyle(color: s.muted)),
            Text('المكسب منه', style: TextStyle(color: s.muted, fontSize: 11.5)),
          ]),
        ]),
        const SizedBox(height: 10),
        StatGrid([
          ('الباقة', StatGrid.v(x.s('plan').isEmpty ? '—' : x.s('plan'))),
          ('ردود', StatGrid.v(fmt(x.i('msgs')))),
          ('تكلفة Claude', StatGrid.v(egp2(x.n('cost')))),
          ('آخر الشهر', StatGrid.v(money(x.n('proj')))),
          ('بيدفع في الشهر', StatGrid.v(x.n('pays') != 0 ? money(x.n('pays')) : '—')),
          (
            'من رصيده',
            use == null
                ? StatGrid.v('—')
                : Padding(
                    padding: const EdgeInsets.only(top: 6, bottom: 2),
                    child: Row(children: [
                      Expanded(child: FnBar(use > 100 ? 100 : use)),
                      const SizedBox(width: 8),
                      Text(pct(use), style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w600)),
                    ]),
                  )
          ),
        ]),
      ]),
    );
  }

  // ---------- «📅 آخر ٦ شهور» ----------
  static String monthLabel(String ym) => '${monthName(ym)} ${arDigits(ym.split('-').first)}';

  Widget _history(BuildContext context, Json o) {
    final s = Sb.of(context);
    final h = o.ls('history');
    // what came in that month, the rent («الإيجار», Kind 'shop') too
    double rev(Json x) => x.n('plan') + x.n('topup') + x.n('wa') + x.n('council') + x.n('shop');
    return Expand(
      title: '📅 آخر ٦ شهور',
      sub: 'الفلوس اللي دخلت كل شهر، وتكلفة Claude فيه.',
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        MonthBars(
          monthsYm: [for (final x in h) x.s('month')],
          a: [for (final x in h) rev(x)],
          b: [for (final x in h) x.n('claude')],
          aLabel: 'الإيرادات',
          bLabel: 'تكلفة Claude',
          format: (v) => money(v),
        ),
        const SizedBox(height: 12),
        for (final x in h.reversed) ...[
          CardBox(
            color: s.soft,
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Row(children: [
                Expanded(child: Text(monthLabel(x.s('month')), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15))),
                Text('الفرق ', style: TextStyle(color: s.muted, fontSize: 12.5)),
                signedText(context, rev(x) - x.n('claude')),
              ]),
              const SizedBox(height: 10),
              StatGrid([
                ('باقات', StatGrid.v(money(x.n('plan')))),
                ('رسايل إضافية', StatGrid.v(money(x.n('topup')))),
                ('واتساب', StatGrid.v(money(x.n('wa')))),
                ('فكّر معانا', StatGrid.v(money(x.n('council')))),
                ('الإيجار', StatGrid.v(money(x.n('shop')))),
                ('تكلفة Claude · ${fmt(x.i('msgs'))} رد', StatGrid.v(egp2(x.n('claude')))),
              ]),
            ]),
          ),
          const SizedBox(height: 10),
        ],
      ]),
    );
  }

  // ---------- «⚙️ مصاريفك التانية» ----------
  Widget _settings(BuildContext context, Json o) {
    const kb = TextInputType.numberWithOptions(decimal: true);
    return Expand(
      title: '⚙️ مصاريفك التانية',
      sub: 'عشان صافي الربح يبقى حقيقي. كله بالجنيه في الشهر.',
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Field(waCostC, 'تكلفة كل رقم واتساب مربوط (عند مزوّد الواتساب)', keyboard: kb, dir: TextDirection.ltr),
        const SizedBox(height: 12),
        Field(fixedC, 'مصاريف ثابتة: الاستضافة والدومين وأي حاجة تانية', keyboard: kb, dir: TextDirection.ltr),
        const SizedBox(height: 12),
        Field(bufC, 'احتياطي فوق تكلفة Claude المتوقعة (%)', keyboard: kb, dir: TextDirection.ltr),
        const SizedBox(height: 14),
        BusyButton('حفظ', onPressed: _saveSettings, done: 'اتحفظ ✓', expand: true),
      ]),
    );
  }

  /// what the server reads: the number typed (Arabic digits too), or the text as it is so the server says what's wrong with it
  static String _num(String t) {
    final v = readNumber(t);
    return v == null ? t.trim() : plainNum(v);
  }

  Future<void> _saveSettings() async {
    final r = await Api.I.sa('money-settings', body: {'waCostEgp': _num(waCostC.text), 'fixedEgp': _num(fixedC.text), 'bufferPct': _num(bufC.text)}, q: _qs);
    if (!mounted) return;
    setState(() => _show(r, fresh: false));
  }
}
