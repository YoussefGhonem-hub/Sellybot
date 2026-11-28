// «الإشعارات»: which kinds reach this phone, whether the phone allows them, the live connection (SignalR) and how a closed app
// still hears about things (Android: a check every 15 minutes; iPhone: Apple's push).
import 'dart:io';

import 'package:material_ui/material_ui.dart';

import '../../core/api.dart';
import '../../core/background.dart';
import '../../core/live.dart';
import '../../core/notify.dart';
import '../../core/push.dart';
import '../../core/signalr.dart';
import '../../ui/kit.dart';

class NotifySettingsScreen extends StatefulWidget {
  const NotifySettingsScreen({super.key});
  @override
  State<NotifySettingsScreen> createState() => _NotifySettingsScreenState();
}

class _NotifySettingsScreenState extends State<NotifySettingsScreen> {
  Set<String>? kinds;

  @override
  void initState() {
    super.initState();
    Notify.I.kinds().then((k) => mounted ? setState(() => kinds = k) : null);
  }

  Future<void> toggle(String type, bool on) async {
    final k = {...?kinds};
    on ? k.add(type) : k.remove(type);
    setState(() => kinds = k);
    await Notify.I.setKinds(k);
    await Push.sync();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'الإشعارات',
      body: ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 40), children: [
        ValueListenableBuilder<LiveState>(
          valueListenable: Live.I.state,
          builder: (context, st, _) {
            final on = st == LiveState.live;
            return CardBox(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(children: [
                  const Expanded(child: Text('الاتصال المباشر', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16))),
                  Pill(on ? 'متصل' : st == LiveState.off ? 'مقفول' : 'بيحاول يتصل', color: on ? s.ok : st == LiveState.off ? s.muted : s.warn),
                ]),
                const SizedBox(height: 6),
                Text(
                    on
                        ? 'والتطبيق مفتوح، ${Api.I.merchant ? 'أي أوردر أو رسالة جديدة' : 'أي طلب أو تذكرة جديدة'} بيوصلك إشعارها في ثواني${Live.I.transport == 'longPolling' ? ' (بطريقة الانتظار، لإن الشبكة دي مش بتسمح بالاتصال المفتوح)' : ''}.'
                        : 'لما الاتصال يرجع هيجيبلك اللي فاتك.',
                    style: TextStyle(color: s.muted, height: 1.6)),
                const SizedBox(height: 8),
                OutlinedButton.icon(onPressed: () => Live.I.resume(), icon: const Icon(Icons.refresh_rounded), label: const Text('اتصل تاني')),
              ]),
            );
          },
        ),
        const SizedBox(height: 12),
        CardBox(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            const Text('والتطبيق مقفول', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
            const SizedBox(height: 6),
            Text(
                Platform.isIOS
                    ? Api.I.merchant ? 'Apple بتوصّل الإشعار للـ iPhone والتطبيق مقفول.' : 'Apple بتوصّل الإشعار للـ iPhone والتطبيق مقفول، لو مفتاح Apple متسجّل على السيرفر (الإعدادات > إشعارات iPhone).'
                    : 'الموبايل بيسأل السيرفر كل ربع ساعة تقريبًا على الجديد ويوريلك إشعار. أندرويد ممكن يأخّره شوية لو البطارية في وضع التوفير.',
                style: TextStyle(color: s.muted, height: 1.6)),
            const SizedBox(height: 8),
            Wrap(spacing: 8, runSpacing: 8, children: [
              BusyButton('اسمح بالإشعارات', ghost: true, icon: Icons.notifications_active_outlined, onPressed: () async {
                final ok = await Notify.I.ask();
                if (!context.mounted) return;
                toast(context, ok ? 'الإشعارات مسموحة ✅' : 'الموبايل رافض الإشعارات. افتح إعدادات الموبايل > التطبيقات > Sellybot > الإشعارات.', error: !ok);
                if (ok) await Push.register();
              }),
              BusyButton('جرّب إشعار', ghost: true, icon: Icons.campaign_outlined, onPressed: () async {
                await Notify.I.show({'key': 'test-${DateTime.now().millisecondsSinceEpoch}', 'type': Api.I.merchant ? 'order' : 'request', 'title': '✅ الإشعارات شغالة', 'body': 'ده إشعار تجربة من Sellybot.', 'route': Api.I.merchant ? '/m/notify' : '/settings/notify'});
              }),
              if (Platform.isAndroid)
                BusyButton('افحص الجديد دلوقتي', ghost: true, icon: Icons.sync_rounded, onPressed: () async {
                  final n = await checkNow();
                  if (context.mounted) toast(context, n == 0 ? 'مفيش جديد من آخر فحص.' : 'جالك ${fmt(n)} إشعار.');
                }),
            ]),
          ]),
        ),
        const SizedBox(height: 18),
        const Text('توصلك إشعارات إيه؟', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
        Text('الاختيار ده للموبايل ده بس. الأرقام اللي على التبويبات بتفضل شغالة في كل الأحوال.', style: TextStyle(color: s.muted, fontSize: 13)),
        const SizedBox(height: 8),
        if (kinds == null)
          const Center(child: Padding(padding: EdgeInsets.all(20), child: CircularProgressIndicator()))
        else
          CardBox(
            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 4),
            child: Column(children: [
              for (final k in currentKinds) SwitchRow(title: k.title, sub: k.hint, value: kinds!.contains(k.type), onChanged: (v) => toggle(k.type, v)),
            ]),
          ),
      ]),
    );
  }
}
