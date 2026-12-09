// «الحساب» for a store owner (phase 1): the store's name and email, its stores, the phones signed in, the password, the
// notifications, the app's look and lock, «الجديد», deleting the account, and «اخرج».
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/lock.dart';
import '../../core/me.dart';
import '../../core/session.dart';
import '../../core/theme.dart' show ThemeChoice;
import '../../ui/kit.dart';

class AccountScreen extends StatefulWidget {
  const AccountScreen({super.key});
  @override
  State<AccountScreen> createState() => _AccountScreenState();
}

class _AccountScreenState extends State<AccountScreen> {
  bool canLock = false;

  @override
  void initState() {
    super.initState();
    AppLock.I.available().then((v) {
      if (mounted) setState(() => canLock = v);
    });
  }

  /// «⏸️ وقّف حسابي مؤقتًا» / «▶️ رجّع حسابي» (app.ashx pause, Pause.cs)
  Future<void> _pause(Json me) async {
    final on = me.s('status') == 'active';
    var why = '';
    if (on) {
      final t = await prompt(context,
          title: 'توقّف حسابك مؤقتًا؟',
          body: 'المساعد مش هيرد على زباينك على أي قناة، ومتجرك على «متجري» هيتقفل، وكل الرسايل اللي بتتبعت لوحدها هتقف (العروض وتأكيد الأوردرات والسلة المتروكة والشحن والتقارير). مفيش حاجة بتتمسح، وأيام باقتك ماشية. وترجّعه في أي وقت من نفس المكان.',
          hint: 'ليه بتوقفه؟ (اختياري)',
          multiline: true,
          maxLength: 300,
          ok: 'وقّفه');
      if (t == null || !mounted) return;
      why = t;
    } else if (!await confirm(context, title: 'ترجّع حسابك؟', body: 'المساعد والمتجر والرسايل التلقائية هيرجعوا يشتغلوا على طول.', ok: 'رجّعه')) {
      return;
    }
    try {
      final r = await Api.I.app('pause', body: {'on': on, 'why': why});
      await Me.I.reload();
      if (mounted) toast(context, r.s('message', on ? 'حسابك وقف مؤقتًا ⏸️' : 'حسابك رجع يشتغل ✅'));
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    Widget link(String icon, String title, String route, {String? sub, Color? color}) => ListTile(
          leading: Text(icon, style: const TextStyle(fontSize: 22)),
          title: Text(title, style: color == null ? null : TextStyle(color: color)),
          subtitle: sub == null ? null : Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5)),
          trailing: Icon(Icons.chevron_left_rounded, color: s.muted),
          onTap: () => context.push(route),
        );
    Widget group(List<Widget> rows) => CardBox(
          padding: EdgeInsets.zero,
          child: Column(children: [
            for (var i = 0; i < rows.length; i++) ...[if (i > 0) Divider(height: 1, indent: 56, color: s.line), rows[i]],
          ]),
        );
    final android = !kIsWeb && Platform.isAndroid;
    return SbPage(
      title: 'الحساب',
      body: ValueListenableBuilder(
        valueListenable: Me.I,
        builder: (context, me, _) => Items([
          CardBox(
            child: Row(children: [
              Avatar(Me.I.name.isEmpty ? 'م' : Me.I.name),
              const SizedBox(width: 12),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(Me.I.name, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
                  Text(Me.I.email, textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 13)),
                  Text('المعرّف: ${Me.I.slug} · ${me.s('status') == 'active' ? 'شغال' : me.m('paused').isNotEmpty ? 'واقف مؤقتًا' : 'موقوف'}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
              ),
            ]),
          ),
          group([
            link('🏪', 'متاجرك', '/m/brands', sub: 'افتح متجر تاني من نفس حسابك'),
            link('📱', 'الأجهزة اللي داخلة', '/m/devices'),
            link('🔑', 'غيّر الباسورد', '/m/password'),
            link('🔔', 'الإشعارات', '/m/notify', sub: 'توصلك إشعارات إيه على الموبايل ده'),
            link('✨', 'الجديد في Sellybot', '/m/news'),
          ]),
          CardBox(
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              const Text('شكل التطبيق', style: TextStyle(fontWeight: FontWeight.w600)),
              const SizedBox(height: 10),
              ValueListenableBuilder<ThemeMode>(
                valueListenable: ThemeChoice.I,
                builder: (context, m, _) => SegmentedButton<ThemeMode>(
                  showSelectedIcon: false,
                  segments: const [
                    ButtonSegment(value: ThemeMode.system, label: Text('زي الموبايل'), icon: Icon(Icons.brightness_auto_rounded)),
                    ButtonSegment(value: ThemeMode.light, label: Text('فاتح'), icon: Icon(Icons.light_mode_rounded)),
                    ButtonSegment(value: ThemeMode.dark, label: Text('غامق'), icon: Icon(Icons.dark_mode_rounded)),
                  ],
                  selected: {m},
                  onSelectionChanged: (v) => ThemeChoice.I.set(v.first),
                ),
              ),
            ]),
          ),
          if (canLock || android)
            CardBox(
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 4),
              child: ListenableBuilder(
                listenable: AppLock.I,
                builder: (context, _) => Column(children: [
                  if (canLock)
                    SwitchRow(
                      title: 'قفل التطبيق بالبصمة',
                      sub: 'بيطلب البصمة أو الوش أو رمز الموبايل لما التطبيق يفتح، ولما ترجعله بعد دقيقة.',
                      value: AppLock.I.on,
                      onChanged: (v) async {
                        final ok = await AppLock.I.setOn(v);
                        if (!ok && context.mounted) toast(context, 'الموبايل مأكّدش إنه انت، فالقفل ماشتغلش.', error: true);
                      },
                    ),
                  if (android)
                    SwitchRow(
                      title: 'اخفي صفحات الفلوس من الصور',
                      sub: 'صفحات «باقتي» والدفع مابيتعملهاش screenshot، ومابتظهرش في قايمة التطبيقات المفتوحة.',
                      value: AppLock.I.hideMoney,
                      onChanged: (v) => AppLock.I.setHideMoney(v),
                    ),
                ]),
              ),
            ),
          // «⏸️ وقّف حسابي مؤقتًا» (Pause.cs): the bot, the «متجري» site and every automatic message stop; he lifts it from here. An admin's stop is the admin's to lift.
          if (me.s('status') == 'active' || me.m('paused').s('by') == 'owner' || me.m('paused').isEmpty)
            CardBox(
              padding: EdgeInsets.zero,
              child: ListTile(
                key: const ValueKey('acct-pause'),
                leading: Text(me.s('status') == 'active' ? '⏸️' : '▶️', style: const TextStyle(fontSize: 22)),
                title: Text(me.s('status') == 'active' ? 'وقّف حسابي مؤقتًا' : 'رجّع حسابي يشتغل'),
                subtitle: Text(
                    me.s('status') == 'active'
                        ? 'سفر أو إجازة؟ البوت والمتجر والرسايل التلقائية بيقفوا ومفيش حاجة بتتمسح.'
                        : 'واقف بطلبك${me.m('paused').s('at').isEmpty ? '' : ' من ${date(me.m('paused').s('at'))}'}. دوس يرجع يشتغل على طول.',
                    style: TextStyle(color: s.muted, fontSize: 12.5)),
                trailing: Icon(Icons.chevron_left_rounded, color: s.muted),
                onTap: () => _pause(me),
              ),
            )
          else
            Note('الحساب واقف مؤقتًا من إدارة Sellybot، فالرجوع بيبقى منهم. كلّمهم من «الدعم الفني» أو واتساب 01041775955.', color: s.warn, icon: '⏸️'),
          group([link('🗑️', 'امسح حسابي', '/m/delete', color: s.err)]),
          BusyButton('اخرج', ghost: true, danger: true, expand: true, icon: Icons.logout_rounded, onPressed: () async {
            if (!await confirm(context, title: 'تخرج من التطبيق؟', body: 'هتحتاج تدخل تاني بالإيميل والباسورد، والإشعارات هتوقف على الموبايل ده.', ok: 'اخرج', danger: true)) return;
            await Session.I.logout();
          }),
        ]),
      ),
    );
  }
}
