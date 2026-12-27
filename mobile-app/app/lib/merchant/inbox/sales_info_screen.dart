// /m/sales-info: «الزباين» ← «معلومات» (the user, 2026-12-27), the web's data-panel="salesinfo": what each page under «زباينك» does and
// how the owner gains from it. The same words as dashboard.html; the facts are sitebot's (21-customers.md, 24-sellychat.md,
// 10-whatsapp-growth-features.md, 22-whats-new.md, 18-send-an-offer.md). A card whose feature the plan hides isn't shown (Me.can).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import '../channels/common.dart' show Panel;
import '../channels/quiet_time.dart';

class SalesInfoScreen extends StatelessWidget {
  const SalesInfoScreen({super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final me = Me.I;
    Widget dot(String b, String t) => Padding(
          padding: const EdgeInsets.only(bottom: 8),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Padding(padding: const EdgeInsets.only(top: 9), child: Container(width: 5, height: 5, decoration: BoxDecoration(color: s.brand, shape: BoxShape.circle))),
            const SizedBox(width: 10),
            Expanded(
              child: Text.rich(TextSpan(children: [TextSpan(text: b, style: const TextStyle(fontWeight: FontWeight.w700)), TextSpan(text: ' $t')]),
                  style: const TextStyle(height: 1.7, fontSize: 14)),
            ),
          ]),
        );
    Widget go(String label, String route) => Align(
        alignment: AlignmentDirectional.centerStart,
        child: OutlinedButton(onPressed: () => route == '/m/chats' ? context.go(route) : context.push(route), child: Text('افتح «$label» ←')));
    Widget step(int n, String b, String t) => Padding(
          padding: const EdgeInsets.only(bottom: 10),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            CircleAvatar(radius: 13, backgroundColor: s.brand, child: Text('$n', style: const TextStyle(color: Colors.white, fontSize: 13, fontWeight: FontWeight.w700))),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(b, style: const TextStyle(fontWeight: FontWeight.w700)),
                Text(t, style: TextStyle(color: s.muted, fontSize: 13, height: 1.65)),
              ]),
            ),
          ]),
        );
    return SbPage(
      title: 'زباينك: كل صفحة بتعمل إيه؟',
      body: Items([
        Text('الصفحات اللي تحت «الزباين» بتساعدك تعرف زبونك، وترد عليه، وتبيعله تاني. دي كل واحدة، وتستفيد منها إزاي.', style: TextStyle(color: s.muted, height: 1.6)),
        const SizedBox(height: 4),
        if (me.can('crm'))
          Panel(title: 'زبايني', sub: 'ملف لكل زبون برقم موبايله: أوردراته وحالة كل واحد، وكلامه معاك، وملاحظاتك عليه.', children: [
            dot('اعرف زبونك قبل ما ترد:', 'دوّر برقمه أو اسمه، واكتب ملاحظة زي مقاسه أو ميعاد التوصيل، وحط علامة زي «مهم» أو «ماتشحنلوش». المساعد كمان بيشوفها ويناديه باسمه.'),
            dot('بيع تاني للي اشترى منك:', 'مجموعات جاهزة زي «اشتروا واختفوا» و«سابوا السلة» و«سألوا وماشتروش»، ومع كل مجموعة «ابعتلهم عرض» (من باقة «المتقدمة»).'),
            dot('وفّر شحنة هترجع:', 'الزبون اللي رجّع قبل كده بيظهرلك عليه تنبيه قبل ما تشحن، فتكلّمه الأول أو تاخد الشحن مقدم (من باقة «المتقدمة»).'),
            dot('ماتنساش حد:', 'كل زبون في مرحلة (مهتم، بنتكلم، اشترى…)، و«المتابعات» بتفكّرك تكلّمه في الميعاد اللي تختاره.'),
            go('زبايني', '/m/crm'),
          ]),
        if (me.can('inbox'))
          Panel(title: 'محادثاتي', sub: 'كل محادثات الواتساب (كل أرقامك) والمسنجر والإنستجرام وتيليجرام في قايمة واحدة.', children: [
            dot('شوف مين مستني رد:', '«مستنية رد» فيها اللي محدش رد عليهم لسه، أو اللي المساعد طلب فيهم حد منكم.'),
            dot('رد من مكان واحد:', 'دوس على المحادثة وردّ، وردّك بيوصل من نفس الرقم أو الصفحة اللي الزبون كلّمك عليها.'),
            dot('المساعد بيفضل يرد:', 'ولما انت أو حد من فريقك يرد على زبون، بيسيبكم في المحادثة دي ${quietWords(quietNow())} (غيّر المدة من «المساعد»). وتقدر تسكّته في محادثة معينة خالص.'),
            dot('ابدأ انت الكلام:', 'اكتب رقم الزبون في البحث، وابعتله واتساب من رقم متجرك.'),
            dot('إشعار:', 'أول ما زبون يكتب بيوصلك إشعار على الموبايل.'),
            go('محادثاتي', '/m/chats'),
          ]),
        Panel(title: 'زباين محتاجينك', sub: 'الزباين اللي المساعد حوّلهم ليك: طلبوا يكلّموا حد، أو عندهم شكوى، أو عايزين حاجة مش في داتاك زي طلب جملة أو مشكلة في أوردر.', children: [
          dot('زبون واحد في سطر واحد:', 'السبب وطلبه، وطلب كام مرة، ووصلك التنبيه ولا لأ.'),
          dot('رد بدوسة:', '«افتح المحادثة»، أو «كلّمه على واتساب» لزبون شات الموقع، وبعدين «خلصت». ولو رديت عليه بنفسك بتتعلّم «خلصت» لوحدها.'),
          dot('ابدأ بيهم كل يوم:', 'الرقم اللي جنب اسمها في القايمة = زباين لسه مستنيينك.'),
          go('زباين محتاجينك', '/m/needs'),
        ]),
        Panel(title: 'السيريالات والضمان', sub: 'اختياري، للي بيبيع قطع ليها سيريال: موبايلات وأجهزة وإلكترونيات.', children: [
          dot('سجّل كل قطعة:', 'السيريال والمنتج، والمورد وتاريخ الشرا والبيع والزبون ومدة الضمان لو عندك. واحدة واحدة أو من ملف Excel.'),
          dot('المساعد يرد على الضمان:', 'الزبون يبعت السيريال مكتوب أو صورته، والمساعد يقوله المنتج واتباع امتى والضمان شغال لحد امتى.'),
          dot('ارجع للمورد على طول:', 'لو القطعة فيها مشكلة، بيجيلك تنبيه فيه القطعة والمورد واتباعت امتى ولمين. والزبون مابيعرفش اسم المورد.'),
          go('السيريالات والضمان', '/m/serials'),
        ]),
        if (me.can('broadcast'))
          Panel(title: 'ابعت عرض', sub: 'عرض أو خبر جديد يوصل لزباينك على الواتساب من رقم متجرك، وعلى تيليجرام من بوت متجرك.', children: [
            dot('اختار مين يوصله:', 'اللي كلّموك، أو اللي عملوا أوردرات، أو مجموعة من «زبايني»، أو أرقامك من ملف Excel.'),
            dot('جرّبه الأول:', 'شوف شكل الرسالة، وابعتها لرقمك قبل ما تبعت للكل.'),
            dot('بيتبعت على مهله', 'عشان رقم متجرك يفضل آمن، وكل رسالة في آخرها «وقف» للي مش عايز.'),
            dot('لما الزبون يرد،', 'المساعد بيرد عليه وهو عارف العرض.'),
            go('ابعت عرض', '/m/offers'),
          ]),
        if (me.can('inbox'))
          Panel(title: 'فريقك', sub: 'موظفينك يردّوا معاك على الزباين من SellyChat، من غير ما يفتحوا لوحة التحكم.', children: [
            dot('كل موظف بحسابه:', 'ضيف اسمه وإيميله، وابعتله الباسورد ولينك الدخول.'),
            dot('وزّعوا المحادثات:', 'كل محادثة ليها مسؤول، والموظف اللي يرد على محادثة مش مع حد بتبقى بتاعته. وزبون معيّن تقدر تخليه دايمًا مع موظف من «زبايني» ← «مسؤول عنه».'),
            dot('ملاحظات وردود جاهزة:', 'ملاحظة للفريق الزبون مابيشوفهاش، وردود جاهزة تكتبها مرة وتبعتها بـ «/».'),
            go('فريقك', '/m/inbox-team'),
          ]),
        Panel(title: 'لو وقتك قليل', children: [
          step(1, 'كل يوم الصبح', '«زباين محتاجينك»، وبعدها «مستنية رد» في «محادثاتي».'),
          step(2, 'كل يوم قبل الشحن', 'بص على تنبيه المرتجع فوق في «زبايني» (من باقة «المتقدمة»).'),
          step(3, 'كل أسبوع', 'مجموعة واحدة من «زبايني»، وعرض واحد ليها من «ابعت عرض».'),
          step(4, 'لما أوردر يرجع', 'اتأكد إن حالته «رجع»، عشان التنبيه يبقى صح.'),
          Note('بلاش عروض كتير لنفس الناس: هيبعتوا «وقف» أو يبلّغوا عن رقمك. ولا ترفض زبون عشان رجّع مرة واحدة، يمكن المقاس كان غلط.', color: s.ok),
        ]),
      ]),
    );
  }
}
