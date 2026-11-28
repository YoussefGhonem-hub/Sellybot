// Files on the phone, for the merchant's screens:
//   - pickImage: the camera or the gallery, made smaller on the phone (JPEG, the web's sizes), with its base64 for the JSON uploads
//   - pickFile: a document from the phone's files (iCloud / Drive too)
//   - shareFile / shareText: the phone's share sheet (an Excel export, a PDF of labels, the store's link)
//   - printHtml / sharePdfFromHtml: a printable page from the server (labels, invoices, the packing list) to the printer or a PDF
//   - QrBox: a QR code of a link
import 'dart:convert';
import 'dart:io';

import 'package:file_picker/file_picker.dart';
import 'package:flutter/foundation.dart';
import 'package:image/image.dart' as img;
import 'package:image_picker/image_picker.dart';
import 'package:material_ui/material_ui.dart';
import 'package:path_provider/path_provider.dart';
import 'package:printing/printing.dart';
import 'package:qr_flutter/qr_flutter.dart';
import 'package:share_plus/share_plus.dart';

import 'kit.dart';

/// a picture ready to send: JPEG bytes (or PNG when [png] was asked), its size, and base64 / a data URL for JSON bodies
class PickedImage {
  final Uint8List bytes;
  final int width, height;
  final String mime;
  const PickedImage(this.bytes, this.width, this.height, this.mime);
  String get base64 => base64Encode(bytes);
  String get dataUrl => 'data:$mime;base64,$base64';
  int get kb => (bytes.length / 1024).ceil();

  /// the same picture again, at most [maxSide] px on its longer side (e.g. the web's 480 px small copy of a product photo)
  /// (a PNG stays a PNG, so a logo's transparency survives)
  Future<PickedImage> smaller(int maxSide, {int quality = 80}) => compute(_resize, (bytes, maxSide, quality, mime == 'image/png', false));
}

PickedImage _resize((Uint8List, int, int, bool, bool) a) {
  final (data, maxSide, quality, png, trim) = a;
  var im = img.decodeImage(data);
  if (im == null) throw ApiError(400, 'bad_image', 'الصورة دي مش مفهومة، جرّب صورة تانية.');
  im = img.bakeOrientation(im);
  if (trim) im = img.trim(im, mode: im.hasAlpha ? img.TrimMode.transparent : img.TrimMode.topLeftColor);
  final long = im.width > im.height ? im.width : im.height;
  if (long > maxSide) {
    im = im.width >= im.height
        ? img.copyResize(im, width: maxSide, interpolation: img.Interpolation.average)
        : img.copyResize(im, height: maxSide, interpolation: img.Interpolation.average);
  }
  final out = png ? img.encodePng(im) : img.encodeJpg(im, quality: quality);
  return PickedImage(Uint8List.fromList(out), im.width, im.height, png ? 'image/png' : 'image/jpeg');
}

/// makes any picture's bytes smaller (e.g. one from pickFile or the server)
Future<PickedImage> resizeImage(Uint8List data, {int maxSide = 1300, int quality = 82, bool png = false, bool trim = false}) => compute(_resize, (data, maxSide, quality, png, trim));

/// the camera or the gallery ([camera] null = ask with a small sheet), then made smaller on the phone.
/// [trim] cuts the empty border around a logo; [png] keeps transparency (a logo). null = the owner cancelled.
Future<PickedImage?> pickImage(BuildContext context, {bool? camera, int maxSide = 1300, int quality = 82, bool png = false, bool trim = false}) async {
  var useCamera = camera;
  if (useCamera == null) {
    final c = await pickFrom<bool>(context, title: 'الصورة منين؟', items: const [true, false], label: (v) => v ? '📷 صوّر دلوقتي' : '🖼️ من الصور');
    if (c == null) return null;
    useCamera = c;
  }
  final x = await ImagePicker().pickImage(source: useCamera ? ImageSource.camera : ImageSource.gallery, requestFullMetadata: false);
  if (x == null) return null;
  return resizeImage(await x.readAsBytes(), maxSide: maxSide, quality: quality, png: png, trim: trim);
}

/// several pictures from the gallery at once (e.g. a product's photos), each made smaller
Future<List<PickedImage>> pickImages({int max = 8, int maxSide = 1300, int quality = 82}) async {
  final list = await ImagePicker().pickMultiImage(limit: max < 2 ? 2 : max, requestFullMetadata: false);
  final out = <PickedImage>[];
  for (final x in list.take(max)) {
    out.add(await resizeImage(await x.readAsBytes(), maxSide: maxSide, quality: quality));
  }
  return out;
}

/// a file from the phone: its bytes and name, or null when cancelled. [exts] e.g. ['xlsx', 'csv']; over [maxMB] says so and gives null.
Future<({Uint8List bytes, String name})?> pickFile(BuildContext context, {List<String>? exts, int maxMB = 10}) async {
  final r = await FilePicker.pickFiles(type: exts == null ? FileType.any : FileType.custom, allowedExtensions: exts);
  final f = r.firstOrNull;
  if (f == null) return null;
  final data = f.path != null ? await File(f.path!).readAsBytes() : null;
  if (data == null) return null;
  if (data.length > maxMB * 1024 * 1024) {
    if (context.mounted) toast(context, 'الملف أكبر من $maxMB ميجا.', error: true);
    return null;
  }
  return (bytes: data, name: f.name);
}

String _mimeOf(String name) {
  final e = name.split('.').last.toLowerCase();
  return switch (e) {
    'xlsx' => 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
    'csv' => 'text/csv',
    'pdf' => 'application/pdf',
    'zip' => 'application/zip',
    'png' => 'image/png',
    'jpg' || 'jpeg' => 'image/jpeg',
    'webp' => 'image/webp',
    'html' => 'text/html',
    _ => 'application/octet-stream',
  };
}

/// the phone's share sheet with a file (saved to the app's temporary folder first)
Future<void> shareFile(BuildContext context, List<int> bytes, String name, {String? mime, String? text}) async {
  try {
    final dir = await getTemporaryDirectory();
    final safe = name.replaceAll(RegExp(r'[\\/:*?"<>|]'), '_');
    final f = File('${dir.path}/$safe');
    await f.writeAsBytes(bytes, flush: true);
    final box = context.mounted ? context.findRenderObject() as RenderBox? : null;
    await SharePlus.instance.share(ShareParams(
      files: [XFile(f.path, mimeType: mime ?? _mimeOf(safe), name: safe)],
      text: text,
      sharePositionOrigin: box == null || !box.hasSize ? null : box.localToGlobal(Offset.zero) & box.size,
    ));
  } catch (e) {
    if (context.mounted) toast(context, 'ماعرفناش نشارك الملف: $e', error: true);
  }
}

/// the phone's share sheet with a text or a link
Future<void> shareText(BuildContext context, String text, {String? subject}) async {
  final box = context.findRenderObject() as RenderBox?;
  await SharePlus.instance.share(ShareParams(
    text: text,
    subject: subject,
    sharePositionOrigin: box == null || !box.hasSize ? null : box.localToGlobal(Offset.zero) & box.size,
  ));
}

/// a server file straight to the share sheet (e.g. `Api.I.bytes('shop.ashx', q: {'a': 'export', 'what': 'orders'})`)
Future<void> shareDownload(BuildContext context, Future<({List<int> bytes, String name, String type})> download, {String? name}) async {
  try {
    final d = await download;
    if (!context.mounted) return;
    await shareFile(context, d.bytes, name ?? d.name, mime: d.type.isEmpty ? null : d.type.split(';').first);
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
  }
}

// Printing.convertHtml is marked deprecated (it uses the phone's own web view), but it is the only way to print the server's HTML pages as they are
// ignore_for_file: deprecated_member_use

/// a printable HTML page (labels, an invoice, the packing list) to the phone's printing screen, which can also save a PDF
Future<void> printHtml(String html, {String name = 'Sellybot'}) =>
    Printing.layoutPdf(name: name, onLayout: (format) => Printing.convertHtml(format: format, html: html));

/// the same page as a PDF to the share sheet (WhatsApp it to the courier, save it to Files)
Future<void> sharePdfFromHtml(BuildContext context, String html, String fileName) async {
  try {
    final pdf = await Printing.convertHtml(html: html);
    if (!context.mounted) return;
    await shareFile(context, pdf, fileName.endsWith('.pdf') ? fileName : '$fileName.pdf', mime: 'application/pdf');
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
  }
}

/// a QR code of [data] on a white square (it must stay readable in dark mode)
class QrBox extends StatelessWidget {
  final String data;
  final double size;
  const QrBox(this.data, {super.key, this.size = 200});
  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(14)),
        child: QrImageView(data: data, size: size, backgroundColor: Colors.white),
      );
}
