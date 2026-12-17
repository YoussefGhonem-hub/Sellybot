// The server asks for a newer app (AppSettings AdminAppMin): nothing else opens until the admin updates.
import 'dart:io';

import 'package:material_ui/material_ui.dart';

import '../../core/session.dart';
import '../../ui/kit.dart';

class UpdateScreen extends StatelessWidget {
  const UpdateScreen({super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: Padding(
            padding: const EdgeInsets.all(28),
            child: Column(mainAxisSize: MainAxisSize.min, children: [
              const Text('⬆️', style: TextStyle(fontSize: 48)),
              const SizedBox(height: 12),
              const Text('حدّث التطبيق', style: TextStyle(fontSize: 22, fontWeight: FontWeight.w700)),
              const SizedBox(height: 8),
              Text('النسخة دي (${arDigits(Api.I.version)}) قديمة. نزّل نسخة ${arDigits(Session.I.appMin)} أو أحدث علشان تكمّل.', textAlign: TextAlign.center, style: TextStyle(color: s.muted, height: 1.6)),
              const SizedBox(height: 20),
              FilledButton(
                onPressed: () => openUrl(context, Platform.isIOS ? 'https://apps.apple.com/app/id6840321578' : 'https://play.google.com/store/apps/details?id=online.sellybot.app'),
                child: Text(Platform.isIOS ? 'افتح App Store' : 'افتح Google Play'),
              ),
              TextButton(onPressed: () => Session.I.logout(), child: const Text('اخرج')),
            ]),
          ),
        ),
      ),
    );
  }
}
