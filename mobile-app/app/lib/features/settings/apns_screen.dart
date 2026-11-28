// «إشعارات iPhone»: Apple's push key on the server (Apns.cs). The .p8 file is usually on the computer, so admin.html's
// «الإعدادات» has the same form; here it can be picked from the phone's files too. The key never comes back from the server.
import 'dart:convert';
import 'dart:io';

import 'package:file_picker/file_picker.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

class ApnsScreen extends StatefulWidget {
  const ApnsScreen({super.key});
  @override
  State<ApnsScreen> createState() => _ApnsScreenState();
}

class _ApnsScreenState extends State<ApnsScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final keyId = TextEditingController(), team = TextEditingController(), bundle = TextEditingController();
  String? pem, fileName;
  bool filled = false;

  @override
  void dispose() {
    for (final c in [keyId, team, bundle]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> pick() async {
    final r = await FilePicker.pickFiles(type: FileType.any);
    if (r.isEmpty) return;
    final f = r.first;
    final bytes = f.path != null ? await File(f.path!).readAsBytes() : null;
    if (bytes == null || bytes.length > 4000) {
      if (mounted) toast(context, 'ده مش ملف مفتاح Apple (.p8).', error: true);
      return;
    }
    final text = utf8.decode(bytes, allowMalformed: true);
    if (!text.contains('BEGIN PRIVATE KEY')) {
      if (mounted) toast(context, 'ده مش ملف مفتاح Apple (.p8).', error: true);
      return;
    }
    final m = RegExp(r'AuthKey_([A-Z0-9]{10})\.p8$', caseSensitive: false).firstMatch(f.name);
    setState(() {
      pem = text;
      fileName = f.name;
      if (m != null) keyId.text = m.group(1)!.toUpperCase();
    });
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'إشعارات iPhone',
      body: LoadView<Json>(
        key: key,
        load: () => Api.I.sa('apns'),
        builder: (context, a, reload) {
          if (!filled) {
            keyId.text = a.s('keyId');
            team.text = a.s('teamId');
            bundle.text = a.s('bundle');
            filled = true;
          }
          final last = a.s('last').split('|');
          return Items([
            CardBox(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(children: [
                  const Expanded(child: Text('🍎 إشعارات Apple', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16))),
                  Pill(a.b('configured') ? 'متفعّلة · ${fmt(a.i('devices'))} iPhone' : a.b('hasKey') ? 'ناقصها Key ID أو Team ID' : 'مش متفعّلة', color: a.b('configured') ? s.ok : s.muted),
                ]),
                const SizedBox(height: 6),
                Text('علشان التطبيق على الـ iPhone يوصله إشعار وهو مقفول، السيرفر بيبعت لـ Apple مباشرة بمفتاح APNs: ملف ‎.p8 من حساب Apple Developer (Keys). المفتاح بيتحفظ على السيرفر ومابيرجعش لأي حد.',
                    style: TextStyle(color: s.muted, height: 1.6)),
                if (last.length == 2 && last[0].isNotEmpty) ...[
                  const SizedBox(height: 8),
                  Text('آخر إرسال ${ago(last[1])}: ${last[0] == 'ok' ? 'Apple استلمه ✓' : 'Apple رفضه (${last[0].replaceFirst(RegExp(r'^error: ?'), '')})'}', style: TextStyle(color: last[0] == 'ok' ? s.ok : s.err, fontSize: 13)),
                ],
              ]),
            ),
            const Note('الأسهل ترفع الملف من الكمبيوتر: لوحة الإدارة على sellybot.online > الإعدادات > «🍎 إشعارات iPhone». أو اختاره من هنا لو الملف على الموبايل.', icon: '💻'),
            CardBox(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                OutlinedButton.icon(onPressed: pick, icon: const Icon(Icons.attach_file_rounded), label: Text(fileName ?? (a.b('hasKey') ? 'اختار ملف جديد (لو عايز تغيّره)' : 'اختار ملف المفتاح (.p8)'))),
                const SizedBox(height: 12),
                Field(keyId, 'Key ID', hint: 'بيتكتب لوحده من اسم الملف', dir: TextDirection.ltr, maxLength: 10),
                const SizedBox(height: 4),
                Field(team, 'Team ID', hint: 'من Membership في حساب Apple Developer', dir: TextDirection.ltr, maxLength: 10),
                const SizedBox(height: 4),
                Field(bundle, 'Bundle ID', hint: 'online.sellybot.app', dir: TextDirection.ltr),
                const SizedBox(height: 12),
                BusyButton('احفظ', done: 'اتحفظ ✅', onPressed: () async {
                  await Api.I.sa('apns', body: {'key': pem ?? '', 'keyId': keyId.text.trim(), 'teamId': team.text.trim(), 'bundle': bundle.text.trim()});
                  setState(() {
                    pem = null;
                    fileName = null;
                  });
                  await reload();
                }),
              ]),
            ),
            if (a.b('configured'))
              BusyButton('ابعت إشعار تجربة لأجهزتي', ghost: true, icon: Icons.send_rounded, onPressed: () async {
                final r = await Api.I.sa('apns-test', body: {});
                final res = r.ls('results');
                if (!context.mounted) return;
                final ok = res.every((x) => x.b('ok'));
                toast(context, res.map((x) => '${x.s('name')}: ${x.b('ok') ? 'وصل ✓' : 'Apple رفضه (${x.s('reason')})'}').join(' · '), error: !ok);
                await reload();
              }),
            if (a.b('hasKey'))
              BusyButton('شيل المفتاح', ghost: true, danger: true, onPressed: () async {
                if (!await confirm(context, title: 'تشيل مفتاح Apple؟', body: 'إشعارات iPhone هتوقف لحد ما ترفعه تاني. أندرويد مش هيتأثر.', ok: 'شيله', danger: true)) return;
                await Api.I.sa('apns', body: {'clear': true});
                filled = false;
                await reload();
              }),
          ]);
        },
      ),
    );
  }
}
