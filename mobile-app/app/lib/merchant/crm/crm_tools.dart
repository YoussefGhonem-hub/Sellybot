// «زبايني»'s two boxes at the top of the web page, as bottom sheets: «➕ ضيف زبون» (customers.ashx?action=add) and
// «⬆️ ارفع أوردرات قديمة» (customers.ashx?action=import, multipart: file + consent=1), and the Excel export (export=1).
import 'package:material_ui/material_ui.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'common.dart';

/// «➕ ضيف زبون»: the customer's file after it (its phone), or null when cancelled
Future<String?> addCustomer(BuildContext context, {String phone = ''}) =>
    showModalBottomSheet<String>(context: context, isScrollControlled: true, useSafeArea: true, builder: (_) => _AddSheet(phone: phone));

class _AddSheet extends StatefulWidget {
  final String phone;
  const _AddSheet({required this.phone});
  @override
  State<_AddSheet> createState() => _AddSheetState();
}

class _AddSheetState extends State<_AddSheet> {
  late final phone = TextEditingController(text: widget.phone);
  final name = TextEditingController(), note = TextEditingController();
  String msg = '';

  @override
  void dispose() {
    phone.dispose();
    name.dispose();
    note.dispose();
    super.dispose();
  }

  Future<void> _go() async {
    setState(() => msg = '');
    final d = <String, dynamic>{'phone': phone.text.trim()};
    if (name.text.trim().isNotEmpty) d['name'] = name.text.trim();
    if (note.text.trim().isNotEmpty) d['note'] = note.text.trim();
    try {
      final r = asJson(await Api.I.post('customers.ashx', d, q: {'action': 'add'}));
      if (mounted) Navigator.pop(context, r.s('phone'));
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: EdgeInsets.fromLTRB(20, 4, 20, 20 + MediaQuery.viewInsetsOf(context).bottom),
      child: SingleChildScrollView(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
          const Text('➕ ضيف زبون', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
          const SizedBox(height: 14),
          TextField(
            controller: phone,
            keyboardType: TextInputType.phone,
            textDirection: TextDirection.ltr,
            maxLength: 25,
            autofocus: widget.phone.isEmpty,
            decoration: const InputDecoration(labelText: 'رقم الموبايل', hintText: '01001234567', counterText: ''),
          ),
          const SizedBox(height: 10),
          Field(name, 'الاسم', hint: 'اختياري', maxLength: 80),
          const SizedBox(height: 4),
          Field(note, 'ملاحظة', hint: 'اختياري، مثلًا: عميل جملة من المنصورة', maxLength: 300),
          if (msg.isNotEmpty) ...[const SizedBox(height: 8), Text(msg, style: TextStyle(color: s.err))],
          const SizedBox(height: 14),
          Row(children: [
            Expanded(child: BusyButton('ضيف وافتح ملفه', onPressed: _go)),
            const SizedBox(width: 10),
            TextButton(onPressed: () => Navigator.pop(context), child: Text('إلغاء', style: TextStyle(color: s.muted))),
          ]),
        ]),
      ),
    );
  }
}

/// «⬆️ ارفع أوردراتك القديمة»: true when something came in (the list loads again)
Future<bool> importOrders(BuildContext context) async =>
    await showModalBottomSheet<bool>(context: context, isScrollControlled: true, useSafeArea: true, builder: (_) => const _ImportSheet()) ?? false;

class _ImportSheet extends StatefulWidget {
  const _ImportSheet();
  @override
  State<_ImportSheet> createState() => _ImportSheetState();
}

class _ImportSheetState extends State<_ImportSheet> {
  ({List<int> bytes, String name})? file;
  bool ok = false, busy = false, any = false;
  String msg = '';
  bool good = false;
  double? sent;

  String _mime(String n) {
    final e = n.split('.').last.toLowerCase();
    return e == 'xlsx' ? 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' : e == 'csv' ? 'text/csv' : 'text/plain';
  }

  Future<void> _pick() async {
    final f = await pickFile(context, exts: ['xlsx', 'csv', 'txt'], maxMB: 5);
    if (f != null && mounted) setState(() => file = (bytes: f.bytes, name: f.name));
  }

  Future<void> _go() async {
    final f = file;
    if (f == null || !ok) {
      setState(() {
        msg = f == null ? 'اختار الملف الأول.' : 'علّم على «دي أوردرات متجري أنا» الأول.';
        good = false;
      });
      return;
    }
    setState(() {
      busy = true;
      msg = '';
      sent = null;
    });
    try {
      final r = asJson(await Api.I.multipart('customers.ashx',
          q: {'action': 'import'},
          fields: {'consent': '1'},
          files: {'file': (bytes: f.bytes, name: f.name, mime: _mime(f.name))},
          onProgress: (a, b) {
            if (mounted && b > 0) setState(() => sent = a / b);
          }));
      var t = (r.i('added') > 0 ? '✅ اتضاف ${ordN(r.i('added'))}.' : '✅ مفيش أوردرات جديدة.') + (r.i('updated') > 0 ? ' واتحدّث ${ordN(r.i('updated'))}.' : '');
      if (r.i('noPhone') > 0) t += ' ${plural(r.i('noPhone'), 'صف واحد', 'صفين', 'صفوف', 'صف')} من غير رقم موبايل صح اتسابوا.';
      if (r.i('noDate') > 0) t += ' ${plural(r.i('noDate'), 'صف واحد', 'صفين', 'صفوف', 'صف')} تاريخهم مش مفهوم اتسابوا.';
      if (!mounted) return;
      setState(() {
        msg = t;
        good = true;
        any = true;
        file = null;
        ok = false;
      });
    } catch (e) {
      if (mounted) {
        setState(() {
          msg = errText(e);
          good = false;
        });
      }
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    const must = ['رقم الموبايل', 'التاريخ'], rest = ['الاسم', 'رقم الطلب', 'الإجمالي', 'الحالة (اتسلم / مرتجع / ملغي)', 'المنتج', 'المدينة'];
    return PopScope(
      canPop: !busy,
      onPopInvokedWithResult: (did, _) {},
      child: Padding(
        padding: EdgeInsets.fromLTRB(20, 4, 20, 20 + MediaQuery.viewInsetsOf(context).bottom),
        child: SingleChildScrollView(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
            Row(children: [
              const Expanded(child: Text('⬆️ ارفع أوردراتك القديمة', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700))),
              IconButton(tooltip: 'اقفل', onPressed: busy ? null : () => Navigator.pop(context, any), icon: const Icon(Icons.close_rounded)),
            ]),
            Text('ملف Excel أو CSV نزّلته من متجرك أو من شركة الشحن. بيه «زبايني» تعرف تاريخ كل زبون من أول يوم، ومين بيرجّع.', style: TextStyle(color: s.muted, height: 1.6)),
            const SizedBox(height: 10),
            Wrap(spacing: 6, runSpacing: 6, children: [
              for (final c in must) Pill(c, color: s.brand),
              for (final c in rest) Pill(c),
            ]),
            const SizedBox(height: 8),
            Text('البرتقاني لازم يكون موجود، والباقي لو عندك. ترتيب الأعمدة مش مهم، المهم إن أول صف فيه أساميها. ولو رفعت نفس الملف تاني مش هيتكرر.',
                style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
            const SizedBox(height: 12),
            OutlinedButton(
              onPressed: busy ? null : _pick,
              style: OutlinedButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 14)),
              child: Column(children: [
                Text(file == null ? '📄 اختار ملف Excel (.xlsx) أو CSV' : '📄 ${file!.name}', textAlign: TextAlign.center, style: const TextStyle(fontWeight: FontWeight.w600)),
                Text('لحد 5 ميجا و 20 ألف أوردر', style: TextStyle(color: s.muted, fontSize: 12)),
              ]),
            ),
            const SizedBox(height: 6),
            CheckRow(title: 'دي أوردرات متجري أنا.', value: ok, onChanged: busy ? null : (v) => setState(() => ok = v)),
            if (msg.isNotEmpty) ...[const SizedBox(height: 6), Note(msg, color: good ? s.ok : s.err)],
            if (busy && sent != null && sent! < 1) ...[const SizedBox(height: 8), LinearProgressIndicator(value: sent)],
            const SizedBox(height: 12),
            Row(children: [
              Expanded(
                child: FilledButton(
                  onPressed: busy ? null : _go,
                  child: Text(busy ? '⏳ بنقرا الملف…' : 'ارفع الملف'),
                ),
              ),
              const SizedBox(width: 10),
              TextButton(onPressed: busy ? null : () => Navigator.pop(context, any), child: Text(any ? 'خلاص' : 'إلغاء', style: TextStyle(color: s.muted))),
            ]),
          ]),
        ),
      ),
    );
  }
}

/// «📥 نزّل Excel»: the list as it's filtered now, to the share sheet
Future<void> exportCustomers(BuildContext context, Map<String, String> query) =>
    shareDownload(context, Api.I.bytes('customers.ashx', q: {...query, 'export': '1'}));
