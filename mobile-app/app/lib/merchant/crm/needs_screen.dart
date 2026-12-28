// «🙋 زباين محتاجينك» (Needs.cs, api/needs.ashx; the web's needs.js): every customer the assistant handed to the store, newest first,
// 10 a page. One row per customer (the latest time, with how many times), «مستنيين» / «اتحلّت» / «الكل», search, «افتح المحادثة»
// (/m/chat), «كلّمه على واتساب» for the site chat, «✓ خلصت». The switch «الزبون محتاجك» on top (growth.ashx handoff).
//   /m/needs?id=<handoff id>   (and /m/growth?needs=<id>: the 🔔's route, a screen every installed app knows)
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../core/me.dart';
import '../../features/wa/widgets.dart' show PageNav;
import '../../ui/kit.dart';
import '../channels/common.dart' show goTo;

class NeedsScreen extends StatefulWidget {
  /// a handoff id: that customer on top (from the notification)
  final int focus;
  const NeedsScreen({super.key, this.focus = 0});
  @override
  State<NeedsScreen> createState() => _NeedsScreenState();
}

const _filters = {'waiting': 'مستنيين', 'done': 'اتحلّت', 'all': 'الكل'};
const _ch = {'wa': ('واتساب', Icons.phone_in_talk_rounded, Color(0xFF1FA855)), 'fb': ('ماسنجر', Icons.chat_bubble_outline_rounded, Color(0xFF0A7CFF)),
  'ig': ('إنستجرام', Icons.camera_alt_outlined, Color(0xFFC13584)), 'tg': ('تيليجرام', Icons.send_rounded, Color(0xFF1D8FC9)), 'web': ('شات الموقع', Icons.language_rounded, Color(0xFFC8582B))};
const _how = {'button': 'دوست «خلصت»', 'reply': 'اترد عليه في المحادثة', 'chat': 'المحادثة اتقفلت في «محادثاتي»', 'old': 'قديم'};

String _local(String p) => p.length == 12 && p.startsWith('20') ? '0${p.substring(2)}' : p.isEmpty ? '' : '+$p';

class _NeedsScreenState extends State<NeedsScreen> {
  Json? d;
  Object? err;
  int page = 1, focus = 0;
  String f = 'waiting', q = '';
  bool busy = false;

  Map<String, String> get _q => {'page': '$page', 'f': f, 'q': q, if (focus > 0) 'focus': '$focus'};

  @override
  void initState() {
    super.initState();
    focus = widget.focus;
    if (focus > 0) f = 'all';
    _load();
  }

  void _got(Json r) {
    d = r;
    err = null;
    page = r.i('page', 1);
    f = r.s('f', f);
    Badges.I.set({...Badges.I.value, 'needs': r.i('waiting')});
  }

  Future<void> _load() async {
    setState(() => busy = true);
    try {
      final r = asJson(await Api.I.get('needs.ashx', q: _q));
      if (mounted) setState(() => _got(r));
    } catch (e) {
      if (mounted) setState(() => err = e);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> _mark(Json it, bool done) async {
    try {
      final r = asJson(await Api.I.post('needs.ashx', {'id': it['id']}, q: {..._q, 'action': done ? 'done' : 'open'}));
      if (!mounted) return;
      setState(() => _got(r));
      toast(context, done ? 'تمام، خلصت ✅' : 'رجعت للمستنيين');
      if (focus > 0) _load();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _switch(bool on) async {
    if (on && !Me.I.can('handoff')) {
      goTo(context, '/m/plan?kind=plans');
      return;
    }
    try {
      await Api.I.post('growth.ashx', {'enabled': on}, q: {'action': 'handoff'});
      if (!mounted) return;
      toast(context, on ? '«الزبون محتاجك» اتفعّلت ✅' : '«الزبون محتاجك» اتقفلت');
      _load();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), v = d;
    final foc = v?.mOrNull('focus');
    final inList = foc != null && v!.l('items').any((x) => asJson(x)['id'] == foc['id']);
    return SbPage(
      title: 'زباين محتاجينك',
      body: v == null
          ? (err != null ? ErrorState(message: errText(err!), onRetry: _load) : const Center(child: CircularProgressIndicator()))
          : RefreshIndicator(
              onRefresh: _load,
              child: ListView(padding: const EdgeInsets.fromLTRB(0, 12, 0, 32), children: [
                Padding(padding: const EdgeInsets.symmetric(horizontal: 16), child: _switchCard(context, s, v.m('switch'))),
                if (foc != null && !inList)
                  Padding(
                    padding: const EdgeInsets.fromLTRB(16, 12, 16, 0),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text('الزبون اللي فتحته من التنبيه:', style: TextStyle(color: s.muted, fontSize: 13)),
                      const SizedBox(height: 6),
                      _card(context, s, foc, v, true),
                    ]),
                  ),
                Padding(
                  padding: const EdgeInsets.fromLTRB(16, 12, 16, 8),
                  child: SearchBox(
                      hint: 'دوّر بالاسم أو الرقم أو الطلب',
                      initial: q,
                      delay: const Duration(milliseconds: 350),
                      onChanged: (t) {
                        q = t.trim();
                        page = 1;
                        focus = 0;
                        _load();
                      }),
                ),
                Chips<String>(
                  values: _filters.keys.toList(),
                  selected: f,
                  label: (k) => _filters[k]!,
                  count: (k) => v.m('counts').i(k),
                  onSelect: (k) {
                    f = k;
                    page = 1;
                    focus = 0;
                    _load();
                  },
                ),
                const SizedBox(height: 10),
                if (v.l('items').isEmpty)
                  EmptyState(
                      q.isNotEmpty
                          ? 'مفيش زباين بالبحث ده.'
                          : f == 'waiting'
                              ? (v.i('every') > 0 ? 'مفيش حد مستنيك دلوقتي 👌' : 'لسه محدش طلب يكلّمك. أول زبون المساعد يحوّله ليك هيظهر هنا.')
                              : f == 'done'
                                  ? 'لسه مفيش حاجة خلصت.'
                                  : 'لسه محدش طلب يكلّمك.',
                      icon: '🙋'),
                for (final it in v.l('items').map(asJson))
                  Padding(padding: const EdgeInsets.fromLTRB(16, 0, 16, 10), child: _card(context, s, it, v, foc != null && it['id'] == foc['id'])),
                PageNav(
                    page: v.i('page', 1),
                    pages: v.i('pages', 1),
                    total: v.i('total'),
                    say: (n) => '${fmt(n)} زبون',
                    onGo: (p) {
                      if (busy) return;
                      page = p;
                      focus = 0;
                      _load();
                    }),
              ]),
            ),
    );
  }

  Widget _switchCard(BuildContext context, Sb s, Json w) {
    final on = w.b('on'), stop = w.s('stop');
    String? warn;
    String? to;
    if (on && stop == 'whatsapp') (warn, to) = ('واتساب المتجر مش مربوط، فالمساعد مش هيحوّلك حد.', '/m/wa');
    if (on && (stop == 'service' || stop == 'plan')) (warn, to) = ('باقتك دلوقتي مش بتشغّل التحويل ليك.', '/m/plan');
    if (on && stop.isEmpty && !w.b('ownerPhone') && !w.b('team')) (warn, to) = ('اكتب رقمك انت على الواتساب في «تقارير وتنبيهات»، عشان التنبيه يوصلك.', '/m/wa?tab=alerts');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(
          title: on ? '«الزبون محتاجك» شغالة' : '«الزبون محتاجك» مقفولة',
          sub: on
              ? 'لما زبون يطلب يكلّم حد أو يشتكي، المساعد يبلّغك على الواتساب ومعاه السبب، ويظهر هنا.'
              : 'شغّلها والمساعد يحوّلك الزبون اللي طلب يكلّم حد، أو عنده شكوى، أو عايز حاجة مهمة مش في داتا متجرك. بيبلّغك على رقمك بالسبب وطلبه. التنبيهات عن تأخير الأوردرات بتظهر هنا كمان حتى وهي مقفولة.',
          value: on,
          onChanged: _switch,
        ),
        if (warn != null) Note('⚠️ $warn', color: s.warn, action: TextButton(onPressed: () => goTo(context, to!), child: const Text('ظبّطه'))),
      ]),
    );
  }

  Widget _card(BuildContext context, Sb s, Json it, Json v, bool hl) {
    final c = _ch[it.s('chan')] ?? _ch['wa']!;
    final phone = it.s('phone'), name = it.s('name');
    final title = name.isNotEmpty ? name : phone.isNotEmpty ? _local(phone) : it.s('chan') == 'wa' ? 'رقمه مخفي' : 'زبون على ${c.$1}';
    final sub = [c.$1, if (name.isNotEmpty && phone.isNotEmpty) _local(phone), if (it.s('line').isNotEmpty) '📲 كتب على ${it.s('line')}'].join(' · ');
    final done = it.b('done'), st = it.s('status'), to = it.s('to');
    final inbox = v.b('inbox') && Me.I.can('inbox') && it.s('chat').isNotEmpty;
    final String al;
    final Color alc;
    if (done) {
      al = '✓ ${_how[it.s('doneHow')] ?? 'خلصت'}${it.s('doneBy').isNotEmpty && it.s('doneHow') != 'old' ? ' · ${it.s('doneBy')}' : ''}${it.s('doneAt').isNotEmpty ? ' · ${ago(it.s('doneAt'))}' : ''}';
      alc = s.muted;
    } else if (st == 'sent') {
      al = to.isNotEmpty ? '✅ اتبلّغ $to على الواتساب' : '✅ وصلك تنبيه على الواتساب';
      alc = s.muted;
    } else if (st == 'pending') {
      al = '⏳ التنبيه بيتبعت';
      alc = s.muted;
    } else {
      al = '⚠️ ${to.isNotEmpty ? 'التنبيه ماوصلش لـ $to. ' : ''}${it.s('note', 'التنبيه ماوصلش على الواتساب')}';
      alc = s.err;
    }
    Widget tag(String t, Color fg, Color bg) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 2),
        decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(99)),
        child: Text(t, style: TextStyle(color: fg, fontSize: 12, fontWeight: FontWeight.w600)));
    return Container(
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(16),
        border: hl ? Border.all(color: s.brand, width: 2) : null,
      ),
      child: CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            CircleAvatar(radius: 20, backgroundColor: c.$3, child: Icon(c.$2, color: Colors.white, size: 20)),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(title, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                Text(sub, maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5)),
              ]),
            ),
            Text(ago(it.s('at')), style: TextStyle(color: s.muted, fontSize: 12)),
          ]),
          const SizedBox(height: 8),
          Wrap(spacing: 6, runSpacing: 4, children: [
            if (!done && it.b('again')) tag('⏰ لسه مستني', s.err, s.err.withValues(alpha: .1)),
            if (it.i('times') > 1) tag('${fmt(it.i('times'))} مرات', s.muted, s.soft),
            if (it.s('reason').isNotEmpty) tag(it.s('reason'), s.brand, s.brand.withValues(alpha: .12)),
            if (done) tag('✓ خلصت', s.ok, s.ok.withValues(alpha: .12)),
          ]),
          const SizedBox(height: 6),
          Text(it.s('want').isNotEmpty ? it.s('want') : it.s('reason'), style: const TextStyle(fontSize: 14, height: 1.6)),
          const SizedBox(height: 4),
          Text(al, style: TextStyle(color: alc, fontSize: 12.5)),
          const SizedBox(height: 8),
          Wrap(spacing: 6, runSpacing: 6, children: [
            if (inbox)
              FilledButton.icon(
                  onPressed: () => goTo(context, '/m/chat?chan=${Uri.encodeComponent(it.s('inbox'))}&chat=${Uri.encodeComponent(it.s('chat'))}'),
                  icon: const Icon(Icons.chat_rounded, size: 18),
                  label: const Text('افتح المحادثة')),
            if (phone.isNotEmpty && (it.s('chan') != 'wa' || !inbox))
              inbox
                  ? OutlinedButton(onPressed: () => openWhatsApp(context, phone), child: const Text('كلّمه على واتساب'))
                  : FilledButton(onPressed: () => openWhatsApp(context, phone), child: const Text('كلّمه على واتساب')),
            OutlinedButton(onPressed: () => _mark(it, !done), child: Text(done ? '↩️ رجّعها مستنية' : '✓ خلصت')),
            if (phone.isNotEmpty && Me.I.can('crm')) TextButton(onPressed: () => goTo(context, '/m/customer?phone=$phone'), child: const Text('👤 ملفه')),
          ]),
        ]),
      ),
    );
  }
}
