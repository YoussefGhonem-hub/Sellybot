// «مش عارف تسجّل؟ كلّمنا على واتساب ونعملك الحساب» under «إنشاء الحساب», on a small phone
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:sellybot/core/theme.dart';
import 'package:sellybot/merchant/base/signup_screen.dart';

void main() {
  testWidgets('the WhatsApp help is under the sign-up button', (t) async {
    t.view.physicalSize = const Size(720, 1280);
    t.view.devicePixelRatio = 2;
    addTearDown(t.view.reset);
    final r = GoRouter(routes: [GoRoute(path: '/', builder: (_, _) => const SignupScreen())]);
    await t.pumpWidget(MaterialApp.router(theme: sbTheme(Brightness.light), routerConfig: r, builder: (_, c) => Directionality(textDirection: TextDirection.rtl, child: c!)));
    await t.pump(const Duration(seconds: 1));
    final wa = find.text('مش عارف تسجّل؟ كلّمنا على واتساب ونعملك الحساب');
    await t.ensureVisible(wa);
    await t.pump(const Duration(milliseconds: 400));
    expect(t.getTopLeft(wa).dy, greaterThan(t.getBottomLeft(find.text('إنشاء الحساب ←')).dy));
    await t.tap(wa);
    await t.pump(const Duration(seconds: 1));
    expect(t.takeException(), isNull);
  });
}
