// Linking a phone to a WhatsApp number (the store's main one, or an extra one): two ways.
//   - «بكود»: the owner types the number, the server asks our WhatsApp server for an 8-character code (Baileys requestPairingCode,
//     POST action=pair {phone}), and the owner types it in WhatsApp on the same phone. Being added on the server now: when the
//     server doesn't know the action yet, this falls back to the QR quietly and doesn't offer the code again this run.
//   - «بالـ QR»: the web's way, polled every 4 s (POST action=qr): scanned from another phone, or the picture sent to one.
// Linked (the QR's answer, or the state polled while a code is on screen) -> onLinked().
import 'dart:convert';
import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../ui/files.dart' show shareFile;
import '../../ui/kit.dart';
import 'common.dart';

/// does the server know action=pair? null = not tried yet this run
bool? pairKnown;

class WaLinkBox extends StatefulWidget {
  /// POST …?action=pair {phone}: {code} (or {linked:true}, or {error})
  final Future<Json> Function(String phone) pair;

  /// POST …?action=qr: {linked, qr, error}
  final Future<Json> Function() qr;

  /// is it linked now (a GET of the state, polled while a code is on screen)
  final Future<bool> Function() linked;
  final Future<void> Function() onLinked;

  /// whose phone: «موبايل المتجر» / «الموبايل اللي عليه الرقم ده»
  final String whose;
  final String phone;
  const WaLinkBox({super.key, required this.pair, required this.qr, required this.linked, required this.onLinked, this.whose = 'موبايل المتجر', this.phone = ''});
  @override
  State<WaLinkBox> createState() => _WaLinkBoxState();
}

class _WaLinkBoxState extends State<WaLinkBox> {
  late bool byCode = pairKnown != false;
  late final phone = TextEditingController(text: widget.phone);
  String code = '', codeErr = '';
  Uint8List? qrPng;
  String qrWait = '⏳ بنجهّز الكود…';
  bool done = false, qrStopped = false;
  late final Poll qrPoll = Poll(const Duration(seconds: 4), _qrTick);
  late final Poll codePoll = Poll(const Duration(seconds: 4), _codeTick);

  @override
  void initState() {
    super.initState();
    if (!byCode) qrPoll.start();
  }

  @override
  void dispose() {
    qrPoll.dispose();
    codePoll.dispose();
    phone.dispose();
    super.dispose();
  }

  Future<void> _linkedNow() async {
    if (done) return;
    done = true;
    qrPoll.stop();
    codePoll.stop();
    await widget.onLinked();
  }

  Future<bool> _qrTick() async {
    if (!mounted || byCode) return false;
    try {
      final r = await widget.qr();
      if (!mounted) return false;
      if (r.b('linked')) {
        await _linkedNow();
        return false;
      }
      final err = r.s('error'), q = r.s('qr');
      setState(() {
        if (err.isNotEmpty) {
          qrPng = null;
          qrWait = '⚠️ $err';
        } else if (q.startsWith('data:image/')) {
          try {
            qrPng = base64Decode(q.substring(q.indexOf(',') + 1));
          } catch (_) {
            qrPng = null;
          }
        } else {
          qrPng = null;
          qrWait = '⏳ بنجهّز الكود…';
        }
      });
    } catch (e) {
      if (!mounted) return false;
      // too many tries in the hour: stop asking, the owner taps «جرّب تاني»
      final stop = e is ApiError && e.status == 429;
      setState(() {
        qrPng = null;
        qrWait = '⚠️ ${errText(e)}';
        qrStopped = stop;
      });
      if (stop) return false;
    }
    return true;
  }

  Future<bool> _codeTick() async {
    if (!mounted || !byCode || code.isEmpty) return false;
    try {
      if (await widget.linked()) {
        await _linkedNow();
        return false;
      }
    } catch (_) {}
    return true;
  }

  void _toQr() {
    codePoll.stop();
    setState(() {
      byCode = false;
      code = '';
      codeErr = '';
    });
    qrPoll.start();
  }

  void _toCode() {
    qrPoll.stop();
    setState(() => byCode = true);
  }

  Future<void> _askCode() async {
    final p = digits(phone.text);
    setState(() => codeErr = '');
    if (p.length < 8) {
      setState(() => codeErr = 'اكتب رقم الواتساب اللي هتربطه، بكود الدولة أو من غيره (مثلًا 01001234567).');
      return;
    }
    try {
      final r = await widget.pair(waNumber(p));
      pairKnown = true;
      if (!mounted) return;
      if (r.b('linked')) {
        await _linkedNow();
        return;
      }
      final c = r.s('code', r.s('pairingCode')).replaceAll(RegExp(r'[\s-]'), '').toUpperCase();
      if (c.isEmpty) {
        setState(() => codeErr = r.s('error').isNotEmpty ? '⚠️ ${r.s('error')}' : 'مقدرناش نجهّز كود دلوقتي، جرّب تاني كمان شوية.');
        return;
      }
      setState(() => code = c);
      codePoll.start(now: false);
    } catch (e) {
      if (isUnknownAction(e)) {
        // the server doesn't do codes yet: the QR, without a word
        pairKnown = false;
        if (mounted) _toQr();
        return;
      }
      if (mounted) setState(() => codeErr = errText(e));
    }
  }

  String get shownCode => code.length == 8 ? '${code.substring(0, 4)}-${code.substring(4)}' : code;

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (pairKnown != false) ...[
          Seg<bool>(values: const [true, false], selected: byCode, label: (v) => v ? '🔢 بكود (من نفس الموبايل)' : '📷 بالـ QR (من موبايل تاني)', onPick: (v) => v ? _toCode() : _toQr()),
          const SizedBox(height: 12),
        ],
        if (byCode) ..._code(context) else ..._qr(context),
      ]),
    );
  }

  List<Widget> _code(BuildContext context) {
    final s = Sb.of(context);
    if (code.isEmpty) {
      return [
        Text('اكتب رقم الواتساب اللي على ${widget.whose}، وهيظهرلك كود تكتبه في واتساب على نفس الموبايل. مش محتاج موبايل تاني.', style: TextStyle(color: s.muted, height: 1.5)),
        const SizedBox(height: 10),
        Field(phone, 'رقم الواتساب', hint: '01001234567', keyboard: TextInputType.phone, dir: TextDirection.ltr),
        if (codeErr.isNotEmpty) ...[const SizedBox(height: 8), Msg(codeErr)],
        const SizedBox(height: 10),
        BusyButton('🔢 اطلب كود الربط', onPressed: _askCode, expand: true),
      ];
    }
    return [
      Text('اكتب الكود ده في واتساب على ${widget.whose}:', style: const TextStyle(fontWeight: FontWeight.w600)),
      const SizedBox(height: 10),
      Center(
        child: Directionality(
          textDirection: TextDirection.ltr,
          child: SelectableText(shownCode, style: TextStyle(fontSize: 34, fontWeight: FontWeight.w800, letterSpacing: 4, color: s.brand, fontFamily: 'monospace')),
        ),
      ),
      const SizedBox(height: 8),
      Center(child: OutlinedButton.icon(onPressed: () => copyText(context, code), icon: const Icon(Icons.copy_rounded, size: 18), label: const Text('انسخ'))),
      const SizedBox(height: 10),
      const Steps([
        ('افتح واتساب على الموبايل ده', 'الموبايل اللي عليه الرقم اللي كتبته.'),
        ('الإعدادات (أو ⋮ على أندرويد) ← الأجهزة المرتبطة ← ربط جهاز', ''),
        ('دوس «الربط برقم الهاتف بدلاً من ذلك»', 'تحت الكاميرا (Link with phone number instead). لو واتساب طلع لك إشعار «أدخل الكود»، دوس عليه على طول.'),
        ('اكتب الكود', 'أول ما يتربط الصفحة هتتحدث لوحدها.'),
      ]),
      const SizedBox(height: 6),
      Text('الكود بيخلص بعد دقايق. لو خلص، اطلب كود جديد.', style: TextStyle(color: s.muted, fontSize: 13)),
      const SizedBox(height: 8),
      Wrap(spacing: 8, runSpacing: 8, children: [
        BusyButton('🔄 اطلب كود جديد', ghost: true, onPressed: _askCode),
        TextButton(
            onPressed: () {
              codePoll.stop();
              setState(() => code = '');
            },
            child: const Text('غيّر الرقم')),
      ]),
    ];
  }

  List<Widget> _qr(BuildContext context) {
    final s = Sb.of(context);
    return [
      Center(
        child: Container(
          width: 230,
          height: 230,
          padding: const EdgeInsets.all(8),
          alignment: Alignment.center,
          decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(14)),
          child: qrPng != null
              ? Image.memory(qrPng!, gaplessPlayback: true, filterQuality: FilterQuality.none)
              : Text(qrWait, textAlign: TextAlign.center, style: const TextStyle(color: Colors.black87)),
        ),
      ),
      const SizedBox(height: 10),
      Text('امسحه من موبايل تاني', style: const TextStyle(fontWeight: FontWeight.w700)),
      const SizedBox(height: 4),
      Steps([
        ('افتح واتساب على ${widget.whose}', ''),
        ('الإعدادات (أو ⋮ على أندرويد) ← الأجهزة المرتبطة ← ربط جهاز', ''),
        ('وجّه الكاميرا على الكود ده', 'الصفحة دي لازم تبقى مفتوحة على موبايل تاني أو كمبيوتر، أو ابعت الكود لموبايل تاني وافتحه عليه.'),
      ]),
      const SizedBox(height: 6),
      Text('الكود بيتغير كل شوية لوحده، فلو مااشتغلش استنى ثواني وجرّب تاني. أول ما يتربط الصفحة هتتحدث لوحدها.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
      const SizedBox(height: 8),
      Wrap(spacing: 8, runSpacing: 8, children: [
        OutlinedButton.icon(
          onPressed: qrPng == null ? null : () => shareFile(context, qrPng!, 'whatsapp-qr.png', mime: 'image/png', text: 'امسح الكود ده من واتساب ← الأجهزة المرتبطة ← ربط جهاز'),
          icon: const Icon(Icons.ios_share_rounded, size: 18),
          label: const Text('ابعته لموبايل تاني'),
        ),
        if (qrStopped)
          TextButton(
              onPressed: () {
                setState(() {
                  qrWait = '⏳ بنجهّز الكود…';
                  qrStopped = false;
                });
                qrPoll.start();
              },
              child: const Text('جرّب تاني')),
      ]),
    ];
  }
}
