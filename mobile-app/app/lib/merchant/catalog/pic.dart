// A product's (or a category's) picture made smaller on the phone, the way the web's SB.shrink does it (shop-admin/app.js):
//   - big: at most 1300 px on the longer side at quality .84; still over 1.3M characters as a data URL: 1100 px at .74; over 1.7M: 900 px at .68
//   - small: 480 px at .8 (the server keeps it as <path>-s.<ext>)
//   - drawn on white first (the web's JPEG path), and the web's two notes: «صغيرة» under 800 px, «ضلمة» when it's dark
// The web sends WebP where the browser can write it; the image package can't, so the phone sends JPEG (the server takes jpg, png, webp).
// No Flutter here: it runs in an isolate (compute) and can be tried with plain `dart`.
import 'dart:convert';
import 'dart:typed_data';

import 'package:image/image.dart' as img;

class ShopPic {
  final String data, small, note;
  final int w, h;
  const ShopPic(this.data, this.small, this.w, this.h, this.note);
}

/// null = not a picture this phone can read (the web says «الصورة دي مش بتتفتح. احفظها JPG وجرّب.»)
ShopPic? shrinkPic(Uint8List bytes) {
  img.Image? src;
  try {
    src = img.decodeImage(bytes);
  } catch (_) {
    return null;
  }
  if (src == null) return null;
  src = img.bakeOrientation(src);
  final w0 = src.width, h0 = src.height, longer = w0 > h0 ? w0 : h0;
  // a PNG's clear parts would come out black in a JPEG: the web fills the canvas white first
  if (src.hasAlpha) {
    final bg = img.Image(width: w0, height: h0, numChannels: 3);
    img.fill(bg, color: img.ColorRgb8(255, 255, 255));
    img.compositeImage(bg, src);
    src = bg;
  }
  final base = src;
  ({String url, int w, int h}) make(int max, int quality) {
    final k = max / longer < 1 ? max / longer : 1.0;
    final w = (w0 * k).round().clamp(1, 100000), h = (h0 * k).round().clamp(1, 100000);
    final im = k < 1 ? img.copyResize(base, width: w, height: h, interpolation: img.Interpolation.average) : base;
    return (url: 'data:image/jpeg;base64,${base64Encode(img.encodeJpg(im, quality: quality))}', w: im.width, h: im.height);
  }

  var big = make(1300, 84);
  if (big.url.length > 1300000) big = make(1100, 74);
  if (big.url.length > 1700000) big = make(900, 68);
  final small = make(480, 80);
  // dark: the mean light of a 24×24 copy (.3 r + .59 g + .11 b under 62)
  var dark = false;
  try {
    final t = img.copyResize(base, width: 24, height: 24, interpolation: img.Interpolation.average);
    var s = 0.0;
    for (final p in t) {
      s += .3 * p.r + .59 * p.g + .11 * p.b;
    }
    dark = s / 576 < 62;
  } catch (_) {}
  final note = [if (longer < 800) 'صغيرة: هتبان مش واضحة على الشاشات الكبيرة', if (dark) 'ضلمة: صوّرها في نور أحسن'].join('، ');
  return ShopPic(big.url, small.url, big.w, big.h, note);
}
