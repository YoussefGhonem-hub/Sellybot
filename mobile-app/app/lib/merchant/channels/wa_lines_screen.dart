// /m/wa-lines «أرقام الواتساب والفريق» (api/wa-lines.ashx, WaLinesHandler in WaLines.cs), the web's #wl card (renderLines):
//   - every number with its state, its 30-day numbers, the employee who holds it (staff {id, name})
//   - an extra number: «🔄 جرّب تاني» (link {id}) while it has no server number, linking by code (pair {id, phone}) or QR (qr {id},
//     every 4 s), «📱 اربط موبايل تاني» (unlink {id} then link again), «🗑️ شيل الرقم» (remove {id}, red)
//   - who gets the alerts in turn, the number the reports come from (report-line {id}) when 2+ are linked
//   - adding one: inside the subscription (add {staff, phone}, then its link box opens), or «ضيف رقم للاشتراك» in «باقتي» (kind=wa)
// Every POST answers with the whole state (a note when there's one).
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../core/sales.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'wa_link.dart';

class MWaLinesScreen extends StatefulWidget {
  const MWaLinesScreen({super.key});
  @override
  State<MWaLinesScreen> createState() => _MWaLinesScreenState();
}

class _MWaLinesScreenState extends State<MWaLinesScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  Json? fresh;
  int? linkId; // the extra number whose link box is open
  bool adding = false;
  String msg = '';
  bool msgOk = false;
  final addStaff = TextEditingController(), addPhone = TextEditingController();
  final staff = <int, TextEditingController>{};

  @override
  void dispose() {
    addStaff.dispose();
    addPhone.dispose();
    for (final c in staff.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<Json> _load() async {
    final d = asJson(await Api.I.get('wa-lines.ashx'));
    fresh = null;
    return d;
  }

  void _say(String t, [bool ok = false]) => setState(() {
        msg = t;
        msgOk = ok;
      });

  /// POST ?action=…: the whole state again; its note shows under the card
  Future<Json?> _post(String action, Json body, [String? ok]) async {
    _say('');
    try {
      final r = asJson(await Api.I.post('wa-lines.ashx', body, q: {'action': action}));
      if (!mounted) return r;
      setState(() => fresh = r);
      if (r.s('note').isNotEmpty) {
        _say(r.s('note'), true);
      } else if (ok != null) {
        toast(context, ok);
      }
      return r;
    } catch (e) {
      if (mounted) _say(errText(e));
      return null;
    }
  }

  TextEditingController _staffOf(Json l) => staff.putIfAbsent(l.i('id'), () => TextEditingController(text: l.s('staff')));

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'أرقام الواتساب والفريق',
        actions: [IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: () => key.currentState?.reload())],
        body: LoadView<Json>(key: key, load: _load, builder: (context, d, reload) => _page(context, fresh ?? d)),
      );

  Widget _page(BuildContext context, Json wl) {
    final s = Sb.of(context);
    if (!wl.b('mainConnected')) {
      return Items([
        Note('اربط رقم المتجر الأساسي الأول من صفحة الواتساب، وبعدين ضيف أرقام تانية.', color: s.info, icon: '📱'),
        FilledButton(onPressed: () => goTo(context, '/m/wa'), child: const Text('افتح صفحة الواتساب')),
      ]);
    }
    final lines = wl.ls('lines');
    final team = wl.ss('team');
    final linked = lines.where((l) => l.b('linked') && l.b('works')).toList();
    return Items([
      Text('عندك أكتر من رقم واتساب وعليهم موظفين؟ اربطهم كلهم، والمساعد يرد على كل رقم. واكتب اسم الموظف جنب رقمه، فلو زبون محتاج حد أو أوردر مردّش، التنبيه يروح للموظفين بالدور.',
          style: TextStyle(color: s.muted, height: 1.55)),
      for (final l in lines) _line(context, l),
      Note(
          team.isNotEmpty
              ? '🔄 تنبيهات «الزبون محتاجك» والأوردرات اللي مردّش عليها بتتوزع بالدور على: ${team.join('، ')}${wl.s('next').isNotEmpty ? '. الدور الجاي على ${wl.s('next')}.' : '.'} بتوصلهم على أرقامهم من رقم تاني من أرقام المتجر، ومعاها لينك يكلّموا الزبون منه.'
              : linked.length >= 2
                  ? '💡 اكتب اسم الموظف جنب رقمه، والتنبيهات («الزبون محتاجك» والأوردرات اللي مردّش عليها) تتوزع عليهم بالدور. لحد كده بتوصلك انت${wl.s('ownerPhone').isNotEmpty ? ' على رقمك.' : '، لو كتبت رقمك في «🚀 مميزات الواتساب».'}'
                  : '💡 لما يبقى عندك رقمين مربوطين أو أكتر وعليهم أسماء الموظفين، التنبيهات تتوزع عليهم بالدور، وتعرف مين بيرد أكتر على الزباين.',
          color: s.info),
      if (linked.length >= 2) _reportLine(context, wl, linked),
      _add(context, wl, lines),
      if (msg.isNotEmpty) Msg(msg, ok: msgOk),
    ]);
  }

  Widget _reportLine(BuildContext context, Json wl, List<Json> choices) {
    final cur = choices.firstWhere((l) => l.i('id') == wl.i('reportLine'), orElse: () => choices.first);
    return CardBox(
      onTap: () async {
        final pick = await pickFrom<Json>(context, title: '📊 التقارير والتنبيهات بتوصلك من رقم', items: choices, label: (l) => l.s('label'), selected: cur);
        if (pick == null || pick.i('id') == cur.i('id')) return;
        await _post('report-line', {'id': pick.i('id')}, 'اتحفظ ✓ التقارير هتوصلك من الرقم ده');
      },
      child: InfoRow('📊 التقارير والتنبيهات بتوصلك من رقم', value: cur.s('label')),
    );
  }

  Widget _line(BuildContext context, Json l) {
    final s = Sb.of(context);
    final id = l.i('id'), main = l.b('main');
    final pill = main
        ? (l.b('linked') ? '✅ مربوط' : '📱 مستني الربط من صفحة الواتساب')
        : !l.b('assigned')
            ? '⏳ بنجهّزلك رقم'
            : !l.b('works')
                ? '⚠️ مش ضمن اشتراكك'
                : l.b('linked')
                    ? '✅ مربوط'
                    : l.b('relink')
                        ? '📵 اتفصل، اربطه تاني'
                        : '📱 مستني تربطه';
    final st = l.m('stats');
    final c = _staffOf(l);
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          CircleAvatar(radius: 13, backgroundColor: s.brand.withValues(alpha: .14), child: Text(fmt(l.i('index')), style: TextStyle(color: s.brand, fontSize: 13, fontWeight: FontWeight.w700))),
          const SizedBox(width: 8),
          Expanded(child: Text(l.s('label'), textDirection: TextDirection.ltr, textAlign: TextAlign.start, style: const TextStyle(fontWeight: FontWeight.w700))),
        ]),
        const SizedBox(height: 6),
        Wrap(spacing: 6, runSpacing: 6, children: [
          if (main) Pill('⭐ الأساسي', color: s.brand),
          Pill(pill, color: l.b('linked') && l.b('works') ? s.ok : s.warn),
          if (l.b('top')) Pill('🏆 أكتر رقم بيرد', color: s.ok),
        ]),
        const SizedBox(height: 6),
        Text(
            '👥 ${fmt(st.i('chats'))} زبون كلّموه · 🤖 ${fmt(st.i('bot'))} رد من المساعد · 🙋 ${fmt(st.i('staff'))} رد من الموبايل${st.i('staffChats') > 0 ? ' (لـ ${fmt(st.i('staffChats'))} زبون)' : ''}${st.i('alerts') > 0 ? ' · 🔔 ${fmt(st.i('alerts'))} تنبيه' : ''} · آخر 30 يوم',
            style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
        const SizedBox(height: 8),
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(child: Field(c, '👤 الموظف اللي ماسكه', hint: 'اسمه (اختياري)', maxLength: 40)),
          const SizedBox(width: 8),
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: BusyButton('💾 حفظ', ghost: true, onPressed: () async {
              final n = c.text.trim();
              await _post('staff', {'id': id, 'name': n}, n.isNotEmpty ? 'اتحفظ اسم الموظف ✓' : 'اتشال اسم الموظف');
            }),
          ),
        ]),
        if (l.s('status').isNotEmpty) Note(l.s('status'), color: s.warn),
        if (!main && linkId == id && l.b('assigned') && l.b('works') && !l.b('linked')) ...[
          const SizedBox(height: 8),
          WaLinkBox(
            key: ValueKey('line-$id'),
            whose: 'الموبايل اللي عليه الرقم ده${l.s('want').isNotEmpty ? ' (${localPhone(l.s('want'))})' : ''}',
            phone: localPhone(l.s('want')),
            pair: (p) async => asJson(await Api.I.post('wa-lines.ashx', {'id': id, 'phone': p}, q: {'action': 'pair'})),
            qr: () async => asJson(await Api.I.post('wa-lines.ashx', {'id': id}, q: {'action': 'qr'})),
            linked: () async => asJson(await Api.I.get('wa-lines.ashx')).ls('lines').any((x) => x.i('id') == id && x.b('linked')),
            onLinked: () async {
              if (!mounted) return;
              toast(context, 'اتربط الرقم 🎉 المساعد هيرد على زباينه من دلوقتي');
              setState(() => linkId = null);
              await key.currentState?.reload();
            },
          ),
        ],
        const SizedBox(height: 8),
        if (main)
          Text('الرقم الأساسي بتربطه وتفكه من صفحة الواتساب، ومنه بتطلع رسايل التأكيد والعروض.', style: TextStyle(color: s.muted, fontSize: 12.5))
        else
          Wrap(spacing: 8, runSpacing: 8, children: [
            if (!l.b('assigned')) BusyButton('🔄 جرّب تاني', ghost: true, onPressed: () => _post('link', {'id': id}).then((_) {})),
            if (l.b('assigned') && l.b('works') && !l.b('linked') && linkId != id)
              FilledButton(onPressed: () => setState(() => linkId = id), child: Text(l.b('relink') ? '📷 اربطه تاني' : '📱 اربط الرقم ده')),
            if (l.b('linked'))
              BusyButton('📱 اربط موبايل تاني', ghost: true, onPressed: () async {
                if (!await confirm(context, title: 'تربط موبايل تاني؟', body: 'هنفك الموبايل الحالي عن الرقم ده، وتربط الموبايل التاني بكود أو بـ QR.', ok: 'كمّل', cancel: 'لأ')) return;
                final r = await _post('unlink', {'id': id});
                if (r != null && mounted) setState(() => linkId = id);
              }),
            BusyButton('🗑️ شيل الرقم', ghost: true, danger: true, onPressed: () async {
              if (!await confirm(context, title: 'تشيل الرقم ده من متجرك؟', body: 'المساعد هيبطّل يرد عليه. محادثاته القديمة بتفضل في الإحصائيات.', ok: 'شيله', cancel: 'سيبه', danger: true)) return;
              if (linkId == id) setState(() => linkId = null);
              await _post('remove', {'id': id}, 'اتشال الرقم');
            }),
          ]),
      ]),
    );
  }

  Widget _add(BuildContext context, Json wl, List<Json> lines) {
    final s = Sb.of(context);
    final full = lines.length >= wl.i('max');
    final unit = wl.n('addUnit'), n = (wl.i('paid') < 1 ? 1 : wl.i('paid')) + 1;
    String t;
    Widget? button;
    if (!wl.b('platform')) {
      t = 'الأرقام الإضافية محتاجة رقمك الأساسي يكون مربوط بالـ QR من هنا. الغي ربطه واربطه تاني بالـ QR.';
    } else if (!wl.b('service')) {
      t = noSales ? 'خدمة الواتساب مش مفعّلة لمتجرك.' : 'فعّل خدمة الواتساب الأول من «باقتي»، وبعدين ضيف أرقامك.';
      if (!noSales) button = FilledButton(onPressed: () => goTo(context, '/m/plan?kind=wa'), child: const Text('📱 فعّل خدمة الواتساب'));
    } else if (full) {
      t = 'وصلت لأقصى عدد أرقام (${fmt(wl.i('max'))}).';
    } else if (wl.b('canAdd')) {
      t = 'اشتراكك شامل ${fmt(wl.i('allowed'))} رقم، ومربوط منهم ${fmt(lines.length)}. ضيف الرقم واربطه من موبايل الموظف.';
      button = adding ? null : OutlinedButton(onPressed: () => setState(() => adding = true), child: const Text('➕ ضيف رقم واتساب'));
    } else if (noSales) {   // the phone: no price and no way to pay (../../core/sales.dart)
      t = 'اشتراكك شامل ${fmt(wl.i('allowed'))} رقم، ومربوط منهم ${fmt(lines.length)}.';
    } else if (!Me.I.value.m('waService').b('always') && (Me.I.value.m('plan').s('name').isEmpty || Me.I.value.m('plan').b('expired'))) {   // numbers go on top of a running plan only
      t = Me.I.value.m('plan').b('expired')
          ? 'باقتك خلصت. جدّدها الأول، وبعدها تقدر تضيف أرقام زيادة لموظفينك.'
          : 'الأرقام الزيادة بتتضاف على باقة شغالة. اشترك في باقة الأول: رقم الواتساب الأول جواها، وبعدها كل رقم زيادة بـ ${fmt(unit)} ج.م في الشهر.';
      button = OutlinedButton(onPressed: () => goTo(context, '/m/plan?kind=plans'), child: const Text('💎 شوف الباقات'));
    } else {
      t = wl.n('addNow') > 0
          ? 'كل رقم زيادة بـ ${fmt(unit)} ج.م في الشهر، ولما يبقى عندك أكتر من رقم كل أرقامك بـ ${fmt(wl.n('multi'))} بدل ${fmt(wl.n('price'))}. خدمة الواتساب بتتجدد بعد ${fmt(wl.i('addDays'))} يوم، فهتدفع دلوقتي ${fmt(wl.n('addNow'))} ج.م بس عن الأيام دي (${fmt(unit)} × ${fmt(wl.i('addDays'))} ÷ ${fmt(30)})، ومن التجديد الجاي: ${fmt(n)} رقم × ${fmt(unit)} = ${fmt(n * unit)} ج.م في الشهر.'
          : wl.b('inPlan')
              ? 'الرقم الأساسي جوه باقتك، وكل رقم زيادة بـ ${fmt(unit)} ج.م في الشهر.'
              : 'كل رقم زيادة بـ ${fmt(unit)} ج.م في الشهر، ولما يبقى عندك أكتر من رقم كل أرقامك بـ ${fmt(wl.n('multi'))} بدل ${fmt(wl.n('price'))}.';
      button = OutlinedButton(onPressed: () => goTo(context, '/m/plan?kind=wa'), child: Text('➕ ضيف رقم للاشتراك (${fmt(wl.n('addNow') > 0 ? wl.n('addNow') : unit)} ج.م)'));
    }
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(t, style: TextStyle(color: s.muted, height: 1.55)),
        if (button != null) ...[const SizedBox(height: 10), button],
        if (adding && wl.b('canAdd') && !full) ...[
          const SizedBox(height: 10),
          Field(addStaff, 'اسم الموظف اللي ماسك الرقم (اختياري)', maxLength: 40),
          const SizedBox(height: 8),
          Field(addPhone, 'رقم الواتساب اللي هتربطه (اختياري)', hint: '01001234567', keyboard: TextInputType.phone, dir: TextDirection.ltr),
          const SizedBox(height: 10),
          Row(children: [
            Expanded(
              child: BusyButton('📱 ضيف الرقم واربطه', onPressed: () async {
                final r = await _post('add', {'staff': addStaff.text.trim(), 'phone': phoneTyped(addPhone.text)});
                if (r == null || !mounted) return;
                addStaff.clear();
                addPhone.clear();
                final added = r.ls('lines').where((l) => l.i('id') == r.i('added')).firstOrNull;
                setState(() {
                  adding = false;
                  if (added != null && added.b('assigned')) linkId = added.i('id');
                });
                if (added != null && added.b('assigned')) toast(this.context, 'اتضاف الرقم ✓ اربطه من موبايله');
              }),
            ),
            const SizedBox(width: 8),
            TextButton(onPressed: () => setState(() => adding = false), child: const Text('إلغاء')),
          ]),
        ],
      ]),
    );
  }
}
