// «🔗 رسايل الترحيب بعد الربط» (admin-growth.js hellos, the card in «الإعدادات», MerchantHello.cs): one WhatsApp message from
// Sellybot's number when a merchant links WhatsApp, Shopify, EasyOrders, a Facebook Page, Instagram, a Telegram bot, or starts their
// «متجري» store. Once per store and kind. GET hellos, POST hellos {k, on} / {k, text} / {k, reset:true}.
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

class HellosScreen extends StatefulWidget {
  const HellosScreen({super.key});
  @override
  State<HellosScreen> createState() => _HellosScreenState();
}

class _HellosScreenState extends State<HellosScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final texts = <String, TextEditingController>{};
  final on = <String, bool>{};
  Json? w;

  @override
  void dispose() {
    for (final t in texts.values) {
      t.dispose();
    }
    super.dispose();
  }

  void _fill(Json d) {
    w = d;
    for (final k in d.ls('kinds')) {
      final id = k.s('k');
      (texts[id] ??= TextEditingController()).text = k.s('text');
      on[id] = k.b('on');
    }
  }

  Future<Json> _load() async {
    final d = await Api.I.sa('hellos');
    _fill(d);
    return d;
  }

  Future<void> _post(Map<String, dynamic> body) async {
    final r = await Api.I.sa('hellos', body: body);
    if (mounted) setState(() => _fill(r));
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'رسايل الترحيب بعد الربط',
      body: LoadView<Json>(key: key, load: _load, builder: (context, d, reload) => _body(context)),
    );
  }

  Widget _body(BuildContext context) {
    final s = Sb.of(context);
    final d = w!;
    return Items([
      Text('أول ما التاجر يربط حساب أو يعمل متجر على «متجري»، بتوصله رسالة واحدة من رقم واتساب Sellybot: مبروك، وإيه اللي اشتغل، والخطوة الجاية. كل رسالة بتتبعت مرة واحدة بس لكل متجر، ولو الإرسال فشل الربط بيكمل عادي.',
          style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6)),
      if (d.s('cant').isNotEmpty) Note('رقم Sellybot مش جاهز، فمش هتتبعت لحد ما تربطه: ${d.s('cant')}', color: s.err, icon: '📵'),
      for (final k in d.ls('kinds')) _kind(context, k),
    ]);
  }

  Widget _kind(BuildContext context, Json k) {
    final s = Sb.of(context);
    final id = k.s('k');
    final sent = 'اتبعتت ${fmt(k.i('sent'))}${k.i('failed') > 0 ? ' · ماوصلتش ${fmt(k.i('failed'))}' : ''}';
    return CardBox(
      padding: EdgeInsets.zero,
      child: Theme(
        data: Theme.of(context).copyWith(dividerColor: Colors.transparent),
        child: ExpansionTile(
          tilePadding: const EdgeInsetsDirectional.symmetric(horizontal: 14),
          childrenPadding: const EdgeInsets.fromLTRB(14, 0, 14, 14),
          expandedCrossAxisAlignment: CrossAxisAlignment.stretch,
          title: Text('${k.s('icon')} ${k.s('title')}', style: const TextStyle(fontWeight: FontWeight.w700)),
          subtitle: Text('${(on[id] ?? false) ? 'شغالة' : 'واقفة'} · $sent${k.b('mine') ? ' · متعدّلة' : ''}', style: TextStyle(color: s.muted, fontSize: 12.5)),
          children: [
            Text('بتتبعت: ${k.s('when')}.', style: TextStyle(color: s.muted, fontSize: 12.5)),
            SwitchRow(
              title: 'ابعت الرسالة دي',
              value: on[id] ?? false,
              onChanged: (v) async {
                setState(() => on[id] = v);
                try {
                  await _post({'k': id, 'on': v});
                  if (mounted) toast(this.context, v ? 'الرسالة شغالة ✅' : 'الرسالة واقفة');
                } catch (e) {
                  if (!mounted) return;
                  setState(() => on[id] = !v);
                  toast(this.context, errText(e), error: true);
                }
              },
            ),
            const SizedBox(height: 8),
            Field(texts[id]!, 'الرسالة', multiline: true, maxLength: 1500, helper: '{المتجر} = اسم متجره، {الدعم} = لينك واتساب الدعم.'),
            const SizedBox(height: 10),
            const Text('شكلها عند التاجر (بعد ما تحفظ)', style: TextStyle(fontWeight: FontWeight.w600)),
            const SizedBox(height: 6),
            Container(
              padding: const EdgeInsets.all(12),
              decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
              child: Text(k.s('preview'), style: const TextStyle(fontSize: 13.5, height: 1.6)),
            ),
            const SizedBox(height: 10),
            BusyButton('حفظ', expand: true, done: 'اتحفظت ✅', onPressed: () => _post({'k': id, 'text': texts[id]!.text})),
            if (k.b('mine'))
              BusyButton('رجّع الكلام الأصلي', ghost: true, expand: true, onPressed: () async {
                if (!await confirm(context, title: 'ترجّع الرسالة الأصلية؟', body: 'الكلام هيرجع زي ما كان أول مرة.', ok: 'رجّعها', cancel: 'سيبها')) return;
                await _post({'k': id, 'reset': true});
              }),
          ],
        ),
      ),
    );
  }
}
