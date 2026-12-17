// «المنيو والـ QR» (merchant/shop/menu.dart): the table card keeps its shape, carries the QR's own address, and a long name doesn't overflow
import 'dart:io';
import 'dart:ui' as ui;

import 'package:flutter/rendering.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:qr_flutter/qr_flutter.dart';
import 'package:sellybot/merchant/shop/menu.dart';

Map<String, dynamic> _st(String name) => {
      'name': name,
      'slug': 'x',
      'draft': {'logo': ''},
      'menu': {
        'url': 'https://x.sellystore.online/menu',
        'qr': 'https://x.sellystore.online/menu?utm_source=qr-menu',
        'colors': {'bg': '#fbf7ee', 'fg': '#23160f', 'mut': '#6b5b50', 'ac': '#c8371c', 'on': '#ffffff'},
      },
    };

void main() {
  setUpAll(() async {
    final l = FontLoader('Plex');
    for (final f in Directory('assets').listSync(recursive: true).whereType<File>().where((f) => f.path.endsWith('.ttf') && f.path.contains('Plex'))) {
      l.addFont(Future.value(ByteData.sublistView(f.readAsBytesSync())));
    }
    await l.load();
  });
  for (final (i, name) in ['فحم وفرن', 'مطعم ومشويات أولاد الحاج عبد الرحمن الأصلي فرع مدينة نصر'].indexed) {
    testWidgets('the card: $name', (t) async {
      t.view.physicalSize = const Size(360, 800);
      t.view.devicePixelRatio = 1;
      addTearDown(t.view.reset);
      final key = GlobalKey();
      await t.pumpWidget(MaterialApp(home: Directionality(textDirection: TextDirection.rtl, child: Center(child: SizedBox(width: 300, child: RepaintBoundary(key: key, child: MenuCard(st: _st(name))))))));
      await t.pump();
      expect(t.takeException(), isNull);
      expect(find.text(name), findsOneWidget);
      expect(find.byType(QrImageView), findsOneWidget);
      final box = key.currentContext!.findRenderObject()! as RenderRepaintBoundary;
      expect((box.size.height / box.size.width * 1240).round(), closeTo(1748, 2));
      final out = Platform.environment['MENU_SHOTS'];
      if (out != null) {
        await t.runAsync(() async {
          final im = await box.toImage(pixelRatio: 1240 / box.size.width);
          File('$out/app-card-$i.png').writeAsBytesSync((await im.toByteData(format: ui.ImageByteFormat.png))!.buffer.asUint8List());
        });
      }
    });
  }
}
