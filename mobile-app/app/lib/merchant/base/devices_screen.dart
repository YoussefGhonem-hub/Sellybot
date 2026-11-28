// «الأجهزة اللي داخلة» for a store owner (app.ashx, StoreApp.cs): the phones signed in to this store (each stays in 30 days from its last use), ending one, and
// «اخرج من الأجهزة التانية» (every other phone and every web sign-in end; this phone stays in).
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

class MDevicesScreen extends StatefulWidget {
  const MDevicesScreen({super.key});
  @override
  State<MDevicesScreen> createState() => _MDevicesScreenState();
}

class _MDevicesScreenState extends State<MDevicesScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  String _icon(String p) => p == 'ios' ? '📱' : p == 'android' ? '🤖' : '💻';

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'الأجهزة اللي داخلة',
      body: LoadView<Json>(
        key: key,
        load: () => Api.I.app('devices', q: {'device': Api.I.deviceToken ?? ''}),
        builder: (context, d, reload) => Items([
          Note('كل موبايل بيفضل داخل ${fmt(d.i('days', 30))} يوم من آخر مرة اتفتح فيها التطبيق. لو موبايل ضاع أو مش بتاعك، اخرّجه من هنا.', icon: '🔐'),
          for (final x in d.ls('devices'))
            CardBox(
              border: x.b('me') ? s.brand.withValues(alpha: .5) : null,
              child: Row(children: [
                Text(_icon(x.s('platform')), style: const TextStyle(fontSize: 26)),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Row(children: [
                      Flexible(child: Text(x.s('name'), style: const TextStyle(fontWeight: FontWeight.w600))),
                      if (x.b('me')) ...[const SizedBox(width: 6), Pill('الجهاز ده', color: s.brand)],
                    ]),
                    Text('آخر استخدام ${ago(x.s('last'))} · من ${date(x.s('created'))}${x.s('version').isEmpty ? '' : ' · نسخة ${arDigits(x.s('version'))}'}${x.b('push') ? ' · إشعارات Apple ✓' : ''}',
                        style: TextStyle(color: s.muted, fontSize: 12.5)),
                  ]),
                ),
                if (!x.b('me'))
                  IconButton(
                    tooltip: 'اخرّجه',
                    icon: Icon(Icons.logout_rounded, color: s.err),
                    onPressed: () async {
                      if (!await confirm(context, title: 'تخرّج «${x.s('name')}»؟', body: 'هيحتاج يدخل تاني بالإيميل والباسورد، وإشعاراته هتوقف.', ok: 'اخرّجه', danger: true)) return;
                      try {
                        await Api.I.app('device-revoke', body: {'id': x.i('id')});
                        if (context.mounted) toast(context, 'خرج ✅');
                        reload();
                      } catch (e) {
                        if (context.mounted) toast(context, errText(e), error: true);
                      }
                    },
                  ),
              ]),
            ),
            BusyButton('اخرج من الأجهزة التانية', danger: true, ghost: true, expand: true, icon: Icons.phonelink_erase_rounded, onPressed: () async {
              if (!await confirm(context,
                  title: 'تخرّج كل الأجهزة التانية؟',
                  body: 'كل موبايل تاني داخل على متجرك هيخرج، وكمان أي متصفح داخل على لوحة التحكم. الموبايل ده بس هيفضل داخل.',
                  ok: 'اخرّجهم',
                  danger: true)) {
                return;
              }
              await Api.I.app('devices-out', body: {'device': Api.I.deviceToken ?? ''});
              if (context.mounted) toast(context, 'خرجوا كلهم ✅ الموبايل ده بس اللي داخل.');
              await reload();
            }),
        ]),
      ),
    );
  }
}
