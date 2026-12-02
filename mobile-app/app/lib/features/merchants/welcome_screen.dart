// «👋 رسالة الترحيب» (admin-growth.js welcome, the card in «الإعدادات»): one WhatsApp message from Sellybot's number to each new
// account, with links. GET welcome, POST welcome {on} / {waitText, text, links:[{title,url}]} / {reset:true}.
// Two texts (2026-12-02): waitText for a web sign-up that hasn't picked «المجانية» yet, text for one whose trial runs (the app's sign-up).
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

class WelcomeScreen extends StatefulWidget {
  const WelcomeScreen({super.key});
  @override
  State<WelcomeScreen> createState() => _WelcomeScreenState();
}

class _Link {
  final TextEditingController title, url;
  _Link(String t, String u) : title = TextEditingController(text: t), url = TextEditingController(text: u);
  void dispose() {
    title.dispose();
    url.dispose();
  }
}

class _WelcomeScreenState extends State<WelcomeScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final text = TextEditingController();
  final wait = TextEditingController();
  final links = <_Link>[];
  Json? w;
  bool? on;

  @override
  void dispose() {
    text.dispose();
    wait.dispose();
    for (final l in links) {
      l.dispose();
    }
    super.dispose();
  }

  void _fill(Json d) {
    w = d;
    on = d.b('on');
    text.text = d.s('text');
    wait.text = d.s('waitText');
    for (final l in links) {
      l.dispose();
    }
    links
      ..clear()
      ..addAll(d.ls('links').map((l) => _Link(l.s('title'), l.s('url'))));
  }

  Future<Json> _load() async {
    final d = await Api.I.sa('welcome');
    _fill(d);
    return d;
  }

  Future<void> _save() async {
    final list = [
      for (final l in links)
        if (l.title.text.trim().isNotEmpty || (l.url.text.trim().isNotEmpty && l.url.text.trim() != 'https://')) {'title': l.title.text.trim(), 'url': l.url.text.trim()},
    ];
    final r = await Api.I.sa('welcome', body: {'waitText': wait.text, 'text': text.text, 'links': list});
    if (mounted) setState(() => _fill(r));
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'رسالة الترحيب',
      body: LoadView<Json>(key: key, load: _load, builder: (context, d, reload) => _body(context)),
    );
  }

  Widget _body(BuildContext context) {
    final s = Sb.of(context);
    final d = w!;
    return Items([
      Text('أول ما حد يعمل حساب جديد برقمه، بتوصله رسالة واحدة من رقم واتساب Sellybot فيها لينكات تساعده يبدأ. اللي بيسجّل من الموقع أو من شات Sellybot تجربته مابتبدأش غير لما يختار «المجانية» في «باقتي»، فبتوصله الرسالة الأولى. واللي بيسجّل من التطبيق تجربته بتبدأ على طول، فبتوصله التانية. بتتبعت مرة واحدة بس لكل حساب، ولو الإرسال فشل الحساب بيتعمل عادي.',
          style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6)),
      if (d.s('cant').isNotEmpty) Note('رقم Sellybot مش جاهز، فمش هتتبعت لحد ما تربطه: ${d.s('cant')}', color: s.err, icon: '📵'),
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          SwitchRow(
            title: 'ابعت رسالة الترحيب للحسابات الجديدة',
            sub: 'اتبعتت ${fmt(d.i('sent'))}${d.i('failed') > 0 ? ' · ماوصلتش ${fmt(d.i('failed'))}' : ''}',
            value: on ?? false,
            onChanged: (v) async {
              setState(() => on = v);
              try {
                final r = await Api.I.sa('welcome', body: {'on': v});
                if (!mounted) return;
                setState(() => on = r.b('on'));
                toast(this.context, v ? 'رسالة الترحيب شغالة ✅' : 'رسالة الترحيب واقفة');
              } catch (e) {
                if (!mounted) return;
                setState(() => on = !v);
                toast(this.context, errText(e), error: true);
              }
            },
          ),
        ]),
      ),
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Field(wait, '🎁 أول الرسالة: لسه مااختارش «المجانية» (من الموقع أو شات Sellybot)', multiline: true, maxLength: 1000),
          const SizedBox(height: 10),
          Field(text, '✅ أول الرسالة: تجربته شغالة (من التطبيق)', multiline: true, maxLength: 1000,
              helper: '{المتجر} = اسم متجره · {أيام التجربة} = مدة التجربة المجانية دلوقتي (${d.s('trialDays')}).'),
          const SizedBox(height: 10),
          const Text('اللينكات (بتتحط تحت الكلام، كل واحد في سطر)', style: TextStyle(fontWeight: FontWeight.w600)),
          for (var i = 0; i < links.length; i++)
            Padding(
              padding: const EdgeInsets.only(top: 10),
              child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Expanded(
                  child: Column(children: [
                    Field(links[i].title, 'اسم اللينك', maxLength: 80),
                    const SizedBox(height: 6),
                    Field(links[i].url, 'اللينك', hint: 'https://…', keyboard: TextInputType.url, dir: TextDirection.ltr),
                  ]),
                ),
                IconButton(
                  tooltip: 'شيل اللينك',
                  onPressed: () => setState(() => links.removeAt(i).dispose()),
                  icon: Icon(Icons.close_rounded, color: s.err),
                ),
              ]),
            ),
          const SizedBox(height: 8),
          Text('اكتب {الدعم} مكان اللينك ويتحط لينك واتساب الدعم.', style: TextStyle(color: s.muted, fontSize: 12.5)),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: TextButton.icon(
              onPressed: links.length >= 12 ? null : () => setState(() => links.add(_Link('', 'https://'))),
              icon: const Icon(Icons.add_rounded),
              label: const Text('لينك'),
            ),
          ),
        ]),
      ),
      Section(title: 'شكلها عند اللي لسه مااختارش «المجانية» (بعد ما تحفظ)', children: [_preview(s, d.s('waitPreview'))]),
      Section(title: 'شكلها عند اللي تجربته شغالة (بعد ما تحفظ)', children: [_preview(s, d.s('preview'))]),
      BusyButton('حفظ', expand: true, done: 'اتحفظت ✅', onPressed: _save),
      BusyButton('رجّع الكلام الأصلي', ghost: true, expand: true, onPressed: () async {
        if (!await confirm(context, title: 'ترجّع رسالة الترحيب الأصلية؟', body: 'الرسالتين واللينكات هيرجعوا زي ما كانوا أول مرة.', ok: 'رجّعها', cancel: 'سيبها')) return;
        final r = await Api.I.sa('welcome', body: {'reset': true});
        if (mounted) setState(() => _fill(r));
      }),
    ]);
  }

  Widget _preview(Sb s, String body) => Container(
        padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
        child: Text(body, style: const TextStyle(fontSize: 13.5, height: 1.6)),
      );
}
