// Printing what «متجري» prints: the server's pages (print&kind=label|invoice|prep&ids=, desk.js SB.printUrl) to the phone's printer or
// a PDF to share, and the shipping companies' own labels (ship-labels, ship.js labels()) as the PDF or ZIP they send.
import 'dart:convert';
import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';
import 'package:printing/printing.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'common.dart';

const _kindName = {'label': 'بوليصة', 'invoice': 'فاتورة', 'prep': 'قايمة التجهيز'};

/// a printable page of the server: print it, or share it as a PDF
Future<void> printPage(BuildContext context, String kind, List<int> ids) async {
  final how = await pickFrom<String>(context,
      title: kind == 'prep' ? 'قايمة التجهيز' : ids.length > 1 ? '${kind == 'label' ? 'بوليصات' : 'فواتير'} ${ordersN(ids.length)}' : _kindName[kind] ?? 'طباعة',
      items: const ['print', 'pdf'],
      label: (v) => v == 'print' ? '🖨️ اطبع' : '📄 شاركها PDF',
      sub: (v) => v == 'print' ? 'أو اختار «حفظ PDF» من شاشة الطباعة' : 'ابعتها على الواتساب أو احفظها في الملفات');
  if (how == null || !context.mounted) return;
  try {
    final r = await Api.I.bytes('shop.ashx', q: {'a': 'print', 'kind': kind, 'ids': ids.join(',')});
    final html = utf8.decode(r.bytes);
    final name = kind == 'prep' ? 'prep-${isoDay(DateTime.now())}' : '$kind-${ids.length == 1 ? ids.first : isoDay(DateTime.now())}';
    if (!context.mounted) return;
    if (how == 'print') {
      await printHtml(html, name: name);
    } else {
      await sharePdfFromHtml(context, html, name);
    }
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
  }
}

/// the companies' labels for these orders, in one file (a PDF, or a ZIP of several); some may not have printed (the note says why)
Future<void> carrierLabels(BuildContext context, List<int> ids) async {
  toast(context, 'بنجيب البوليصات من شركة الشحن...');
  try {
    final f = await shopFile({'a': 'ship-labels', 'ids': ids});
    if (!context.mounted) return;
    if (f.note.isNotEmpty) toast(context, f.note, error: true);
    await shareLabelFile(context, f.bytes, f.type, f.name);
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
  }
}

/// a label file: a PDF can go to the printer or the share sheet, a ZIP to the share sheet
Future<void> shareLabelFile(BuildContext context, List<int> bytes, String type, String name) async {
  if (!type.contains('pdf')) {
    await shareFile(context, bytes, name.endsWith('.zip') ? name : '$name.zip', mime: 'application/zip');
    return;
  }
  final how = await pickFrom<String>(context, title: 'البوليصات جاهزة', items: const ['print', 'share'], label: (v) => v == 'print' ? '🖨️ اطبع' : '📤 شارك الملف');
  if (how == null || !context.mounted) return;
  final file = name.endsWith('.pdf') ? name : '$name.pdf';
  if (how == 'print') {
    await Printing.layoutPdf(name: file, onLayout: (_) async => Uint8List.fromList(bytes));
  } else {
    await shareFile(context, bytes, file, mime: 'application/pdf');
  }
}
