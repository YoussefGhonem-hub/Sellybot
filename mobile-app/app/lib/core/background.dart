// Android, app closed: every 15 minutes (Android's shortest) the phone asks the server what's new (GET events since its own
// cursor) and shows it, with the device token if the 12-hour cookie ended. The iPhone gets Apple's pushes instead (Apns.cs).
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:workmanager/workmanager.dart';

import 'api.dart';
import 'json.dart';
import 'notify.dart';

const _task = 'sb-check';

@pragma('vm:entry-point')
void backgroundMain() {
  Workmanager().executeTask((task, input) async {
    WidgetsFlutterBinding.ensureInitialized();
    try {
      await checkNow();
    } catch (e) {
      debugPrint('background check: $e');
    }
    return true;
  });
}

/// one check: what's new since the last one, as notifications
Future<int> checkNow() async {
  await Api.I.init();
  if (!Api.I.hasDevice) return 0;
  final p = await SharedPreferences.getInstance();
  await p.reload();
  final since = p.getString('sb.bgcursor') ?? p.getString('sb.cursor') ?? '';
  final r = Api.I.merchant ? await Api.I.app('events', q: {'since': since}) : await Api.I.sa('events', q: {'since': since});
  await p.setString('sb.bgcursor', r.s('cursor'));
  final list = r.ls('events');
  if (list.isEmpty) return 0;
  await Notify.I.init(background: true);
  for (final e in list) {
    await Notify.I.show(e);
  }
  return list.length;
}

class Background {
  static Future<void> start() async {
    if (kIsWeb || !Platform.isAndroid) return;
    try {
      await Workmanager().initialize(backgroundMain);
      await Workmanager().registerPeriodicTask(_task, _task,
          frequency: const Duration(minutes: 15),
          constraints: Constraints(networkType: NetworkType.connected),
          existingWorkPolicy: ExistingPeriodicWorkPolicy.keep);
    } catch (e) {
      debugPrint('background start: $e');
    }
  }

  static Future<void> stop() async {
    if (kIsWeb || !Platform.isAndroid) return;
    try {
      await Workmanager().cancelByUniqueName(_task);
    } catch (_) {}
  }
}
