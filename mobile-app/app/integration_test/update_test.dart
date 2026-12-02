// «فيه نسخة جديدة» (lib/ui/update.dart): the site says a newer version (admin «📱 تحديث الأبلكيشن» / GitHub), the window comes up on launch,
// «بعدين» closes it, the next launch shows it again. Same driver as merchant_test.dart (build/shots). Set the platform's latest above
// this build first (e.g. Android 1.1.2+5 with pubspec 1.1.1+4):
//   flutter drive --driver=test_driver/integration_test.dart --target=integration_test/update_test.dart --dart-define=SB_BASE=http://localhost:6370
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:sellybot/main.dart' as app;
import 'package:sellybot/ui/update.dart';

void main() {
  final binding = IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  Future<void> wait(WidgetTester t, [int ms = 2500]) async {
    for (var i = 0; i < ms ~/ 100; i++) {
      await t.pump(const Duration(milliseconds: 100));
    }
  }

  testWidgets('the update window', (t) async {
    var at = 'start';
    // ignore: avoid_print
    void step(String s) => print('STEP ${at = s}');
    try {
      step('which is newer');
      expect(AppUpdate.newer('1.1.1+5', '1.1.1', '4'), isTrue);
      expect(AppUpdate.newer('1.1.2', '1.1.1', '4'), isTrue);
      expect(AppUpdate.newer('2.0.0+1', '1.9.9', '400'), isTrue);
      expect(AppUpdate.newer('1.1.1+4', '1.1.1', '4'), isFalse);
      expect(AppUpdate.newer('1.1.1', '1.1.1', '4'), isFalse);
      expect(AppUpdate.newer('1.1.0+99', '1.1.1', '4'), isFalse);
      expect(AppUpdate.newer('', '1.1.1', '4'), isFalse);
      expect(AppUpdate.newer('1.1.1+9', '1.1.1', ''), isFalse);

      await app.main();
      step('the window on launch');
      await wait(t, 9000);
      if (defaultTargetPlatform == TargetPlatform.android) await binding.convertFlutterSurfaceToImage();
      await wait(t, 500);
      expect(find.text('فيه نسخة جديدة من Sellybot'), findsOneWidget);
      expect(find.text('حدّث دلوقتي'), findsOneWidget);
      expect(AppUpdate.I.shown, 1);
      await binding.takeScreenshot('update-window');
      step('«بعدين» closes it');
      await t.tap(find.text('بعدين'));
      await wait(t, 1200);
      expect(find.text('فيه نسخة جديدة من Sellybot'), findsNothing);
      step('the next launch shows it again');
      final again = AppUpdate.I.check();
      await wait(t, 3000);
      expect(find.text('فيه نسخة جديدة من Sellybot'), findsOneWidget);
      expect(AppUpdate.I.shown, 2);
      await t.tap(find.text('بعدين'));
      await wait(t, 1200);
      await again;
    } catch (e, st) {
      // ignore: avoid_print
      print('TEST FAILED at [$at]: $e\n$st');
      rethrow;
    }
  });
}
