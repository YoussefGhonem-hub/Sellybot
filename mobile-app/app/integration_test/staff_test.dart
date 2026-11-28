// A store's «محادثاتي» employee on a real phone or emulator, against a test site:
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/staff_test.dart \
//     --dart-define=SB_BASE=http://localhost:5960 --dart-define=SB_USER=<staff email> --dart-define=SB_PASS=... -d emulator-5554
// From the login: «أنا موظف في متجر» → «المحادثات» → in, their own home only, the chats open, an owner's screen sends them back home,
// and «خروج». Pictures in build/shots/s-*.png.
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/session.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/router.dart';

const user = String.fromEnvironment('SB_USER');
const pass = String.fromEnvironment('SB_PASS');

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('a store employee', (t) async {
    final errors = <String>[];
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    await app.main();
    FlutterError.onError = (d) => errors.add('[$at] ${d.exceptionAsString().split('\n').first}');
    try {
      await wait(t, 4000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      if (Session.I.signedIn) {
        step('sign out');
        await Session.I.logout();
        await wait(t, 2000);
      }
      step('staff login');
      await t.tap(find.text('👥 أنا موظف في متجر'));
      await wait(t, 1500);
      await binding.takeScreenshot('s-login');
      await t.enterText(find.byType(TextField).at(0), user);
      await t.enterText(find.byType(TextField).at(1), pass);
      await t.tap(find.text('ادخل').last);
      await wait(t, 5000);
      expect(Session.I.isStaff, isTrue, reason: 'signed in as staff');
      await binding.takeScreenshot('s-home');

      step('chats');
      await t.tap(find.text('المحادثات').first);
      await wait(t, 4000);
      await binding.takeScreenshot('s-chats');

      step('an owner screen goes home');
      router.go('/m/plan');
      await wait(t, 2000);
      expect(find.text('المحادثات'), findsWidgets, reason: 'back on the staff home');

      step('out');
      await t.tap(find.text('خروج'));
      await wait(t, 3000);
      expect(Session.I.signedIn, isFalse, reason: 'signed out');
    } catch (e, st) {
      // ignore: avoid_print
      print('TEST FAILED at [$at]: $e\n$st');
      FlutterError.onError = FlutterError.presentError;
      rethrow;
    }
    FlutterError.onError = FlutterError.presentError;
    expect(errors.toSet().toList(), isEmpty, reason: 'drawing errors');
  });
}
