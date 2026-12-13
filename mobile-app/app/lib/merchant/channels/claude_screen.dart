// /m/claude «Claude يجهّز متجرك» («ربط Claude», the web dashboard's twin page): the owner adds Sellybot to their own Claude as a custom
// connector (MCP), sends it their files, and Claude fills «متجري» and «علّم مساعدك» by itself.
//   GET  api/ai-apps.ashx            {mcp, guide, prompt, apps:[{id,name,since,last,calls}], history:[{tool,ok,note,at,app}]} (AiAppsHandler, AiConnect.cs)
//   POST api/ai-apps.ashx {revoke}   ends that sign-in (asked first) and answers the same JSON
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../base/paged_rows.dart';
import 'common.dart';

/// what each tool did, in the owner's words (AiTools.cs names); anything else shows its own name
const _toolLabel = {
  'set_store': 'الاسم والقالب',
  'set_contact': 'التواصل وبيانات البايع',
  'set_delivery': 'أسعار التوصيل',
  'set_look': 'الشكل والنصوص',
  'save_section': 'قسم',
  'save_product': 'منتج',
  'add_image_from_url': 'صورة',
  'photo_upload_link': 'لينك رفع صور',
  'save_page': 'صفحة',
  'set_assistant': 'المساعد',
  'add_knowledge': 'علّم مساعدك',
  'preview_link': 'لينك معاينة',
  'submit_for_review': 'اتبعت للمراجعة',
  'connect_store_platform': 'ربط متجرك',
  'connect_whatsapp': 'ربط الواتساب',
  'connect_telegram': 'ربط تيليجرام',
  'secure_key_page': 'لينك مفاتيح',
  'key_page': 'اتربط بمفتاح',
  'set_site_chat': 'الشات على موقعك',
  'set_ad_pixels': 'البيكسل',
};

class MClaudeScreen extends StatelessWidget {
  const MClaudeScreen({super.key});

  Future<Json> _load() async => asJson(await Api.I.get('ai-apps.ashx'));

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'Claude يجهّز متجرك',
        body: LoadView<Json>(load: _load, builder: _body),
      );

  Widget _body(BuildContext context, Json d, Future<void> Function() reload) {
    final s = Sb.of(context);
    final apps = d.ls('apps'), history = d.ls('history');
    final mcp = d.s('mcp'), prompt = d.s('prompt'), guide = d.s('guide');
    final small = TextStyle(color: s.muted, fontSize: 13, height: 1.55);
    return Items([
      Text('اربط Claude بحسابك، وابعتله ملفاتك (Excel أو PDF أو صور المنيو)، وهو يجهّز «متجري» و«علّم مساعدك» لوحده، ويربط حساباتك (Shopify وEasyOrders وWooCommerce والواتساب وتيليجرام وشركات الشحن).', style: TextStyle(color: s.muted, height: 1.6)),
      Section(title: 'اربطه في دقيقة', children: [
        const Steps([
          ('افتح Claude ← الإعدادات ← Connectors ← «إضافة connector مخصص»', ''),
          ('اكتب الاسم Sellybot، وحط اللينك ده، ودوس «Connect»، وادخل بإيميلك وباسورد Sellybot', ''),
          ('ابعتله ملفاتك والبرومبت اللي تحت', ''),
        ]),
        if (mcp.isNotEmpty) CopyBox(mcp),
        Text('Claude المجاني بيسمح بـ connector واحد. ChatGPT بيقدر يعدّل من خلال connector في باقات Business بس.', style: small),
      ]),
      if (prompt.isNotEmpty)
        Section(title: 'البرومبت الجاهز', children: [
          _PromptBox(prompt),
          Text('انسخه وحطه في Claude مع ملفاتك، وكمّل السطر الأخير بنشاطك.', style: small),
        ]),
      Section(title: 'المتوصل بحسابك', children: [
        if (apps.isEmpty)
          CardBox(child: Text('لسه مفيش Claude متوصل بحسابك.', style: TextStyle(color: s.muted, fontSize: 14))),
        for (final a in apps) _AppCard(a, reload),
      ]),
      if (history.isNotEmpty)
        Section(title: 'آخر حاجات عملها', children: [
          CardBox(
            padding: const EdgeInsets.fromLTRB(14, 4, 14, 4),
            child: PagedRows<Json>(   // 10 a page
              items: history,
              say: (n) => '${fmt(n)} حاجة',
              row: (_, h, _) => RecentRow(
                head: _toolLabel[h.s('tool')] ?? h.s('tool'),
                line: h.s('note'),
                status: h.b('ok') ? '' : 'ماتمش',
                tone: s.err,
                small: dateTime(h.s('at')),
              ),
            ),
          ),
        ]),
      if (guide.isNotEmpty)
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: TextButton.icon(onPressed: () => openUrl(context, guide), icon: const Icon(Icons.open_in_new_rounded, size: 18), label: const Text('اقرا الشرح كامل')),
        ),
    ]);
  }
}

/// one AI app signed in on the owner's account, with «الغي» (asked first)
class _AppCard extends StatelessWidget {
  final Json a;
  final Future<void> Function() reload;
  const _AppCard(this.a, this.reload);

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final name = a.s('name').isEmpty ? 'Claude' : a.s('name');
    final last = a.s('last');
    return CardBox(
      child: Row(children: [
        Icon(Icons.auto_awesome, color: s.brand),
        const SizedBox(width: 12),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(name, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
            Text('من ${date(a.s('since'))}', style: TextStyle(color: s.muted, fontSize: 13)),
            if (last.isNotEmpty) Text('آخر استخدام ${dateTime(last)}', style: TextStyle(color: s.muted, fontSize: 13)),
          ]),
        ),
        const SizedBox(width: 8),
        BusyButton('الغي', ghost: true, danger: true, onPressed: () async {
          final ok = await confirm(context,
              title: 'تلغي ربط $name؟', body: 'هيتشال الربط ده، وClaude مش هيقدر يغيّر في متجرك تاني لحد ما تربطه من جديد.', ok: 'الغي الربط', danger: true);
          if (!ok) return;
          await Api.I.post('ai-apps.ashx', {'revoke': a.i('id')});
          if (context.mounted) toast(context, 'اتشال الربط ✅');
          await reload();
        }),
      ]),
    );
  }
}

/// the ready prompt: right to left with its line breaks, and «انسخ البرومبت»
class _PromptBox extends StatelessWidget {
  final String text;
  const _PromptBox(this.text);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.fromLTRB(12, 10, 12, 6),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SelectableText(text, style: const TextStyle(fontSize: 14, height: 1.65)),
        Align(
          alignment: AlignmentDirectional.centerEnd,
          child: TextButton.icon(onPressed: () => copyText(context, text, 'اتنسخ البرومبت ✅'), icon: const Icon(Icons.copy_rounded, size: 18), label: const Text('انسخ البرومبت')),
        ),
      ]),
    );
  }
}
