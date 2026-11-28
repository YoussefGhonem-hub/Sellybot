// Phase 7: «ترجمة المنتجات», the web's translate() (shop-admin/catalog.js, server ShopTranslate.cs), for a store in Arabic and English:
//   translate {skip} → {list: [{id, ar, name, descrAr, descr, options: [{ar, n, v: [[ar, en]]}]}], cats: [{id, ar, name}]}, 12 products a time,
//   the owner reads and changes the English; «سيبه» leaves a product out; «احفظ وكمّل»: translate-save {list, cats}, then the next ones.
//   The Arabic never changes. It counts from the plan's messages (the web says so).
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'common.dart';

class TranslateScreen extends StatefulWidget {
  const TranslateScreen({super.key});
  @override
  State<TranslateScreen> createState() => _TranslateScreenState();
}

class _TranslateScreenState extends State<TranslateScreen> {
  List<Json>? l;
  List<Json> cats = [];
  final skip = <int>[];
  int gen = 0;

  Future<void> ask() async {
    final r = await shopPost('translate', {'skip': skip});
    if (!mounted) return;
    setState(() {
      l = [for (final x in r.ls('list')) copyJson(x)];
      cats = [for (final x in r.ls('cats')) copyJson(x)];
      gen++;
    });
  }

  Future<void> save() async {
    await shopPost('translate-save', {'list': l, 'cats': cats});
    try {
      await ShopSt.load();
    } catch (_) {}
    if (!mounted) return;
    toast(context, 'اتحفظ ✅');
    setState(() {
      l = [];
      cats = [];
    });
    if (ShopSt.st.i('noEn') > skip.length) await ask();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), list = l;
    final done = list != null && list.isEmpty && cats.isEmpty;
    return PopScope(
      canPop: list == null || done,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        if (!await confirm(context, title: 'فيه تعديلات ماتحفظتش. تقفل من غير حفظ؟', ok: 'اقفل من غير حفظ', danger: true)) return;
        if (context.mounted) Navigator.of(context).pop();
      },
      child: SbPage(
        title: 'ترجمة المنتجات',
        body: Column(children: [
          Expanded(
            child: ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 24), children: [
              if (list == null) ...[
                const Text('المساعد بيترجم 12 منتج في المرة، وإنت تراجع وتعدّل قبل ما يتحفظ. العربي مابيتغيّرش.'),
                Hint('${fmt(ShopSt.st.i('noEn'))} منتج وقسم محتاجين ترجمة. بتتحسب من رصيد رسايل باقتك.'),
              ] else if (done)
                const EmptyState('كله متترجم ✅', icon: '🌐')
              else ...[
                if (cats.isNotEmpty)
                  CardBox(
                    child: Gap([
                      const Text('الأقسام', style: TextStyle(fontWeight: FontWeight.w700)),
                      for (var i = 0; i < cats.length; i++) Fld('c$i#$gen', cats[i].s('ar'), cats[i].s('name'), (v) => cats[i]['name'] = v, ltr: true, max: 80),
                    ], gap: 10),
                  ),
                for (var i = 0; i < list.length; i++) Padding(padding: const EdgeInsets.only(top: 12), child: _one(i, s)),
              ],
            ]),
          ),
          Material(
            color: s.card,
            elevation: 8,
            child: SafeArea(
              top: false,
              child: Padding(
                padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
                child: list == null
                    ? BusyButton('ابدأ', expand: true, onPressed: ask)
                    : done
                        ? FilledButton(onPressed: () => Navigator.of(context).pop(true), child: const Text('تمام'))
                        : BusyButton('احفظ وكمّل', expand: true, onPressed: save),
              ),
            ),
          ),
        ]),
      ),
    );
  }

  Widget _one(int i, Sb s) {
    final x = l![i];
    final opts = x['options'] is List ? [for (final o in x['options'] as List) if (o is Map) o.cast<String, dynamic>()] : <Json>[];
    return CardBox(
      child: Gap([
        Row(children: [
          Expanded(child: Text(x.s('ar'), style: const TextStyle(fontWeight: FontWeight.w700))),
          SmallBtn('سيبه', () => setState(() {
                skip.add(x.i('id'));
                l!.removeAt(i);
                gen++;
              })),
        ]),
        Fld('n$i#$gen', 'الاسم', x.s('name'), (v) => x['name'] = v, ltr: true, max: 150),
        if (x.s('descrAr').isNotEmpty) ...[
          Text(x.s('descrAr'), style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
          Fld('d$i#$gen', 'الوصف بالإنجليزي', x.s('descr'), (v) => x['descr'] = v, ltr: true, max: 8000, lines: 4),
        ],
        for (var a = 0; a < opts.length; a++)
          Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Fld('o$i-$a#$gen', opts[a].s('ar'), opts[a].s('n'), (v) => opts[a]['n'] = v, ltr: true, max: 30),
            const SizedBox(height: 6),
            Wrap(spacing: 8, runSpacing: 8, children: [
              for (var b = 0; b < (opts[a]['v'] as List? ?? const []).length; b++)
                SizedBox(
                  width: 140,
                  child: Fld('v$i-$a-$b#$gen', '${((opts[a]['v'] as List)[b] as List)[0]}', '${((opts[a]['v'] as List)[b] as List).length > 1 ? ((opts[a]['v'] as List)[b] as List)[1] : ''}', (v) {
                    final pair = (opts[a]['v'] as List)[b] as List;
                    if (pair.length > 1) {
                      pair[1] = v;
                    } else {
                      pair.add(v);
                    }
                  }, ltr: true, max: 40),
                ),
            ]),
          ]),
      ], gap: 10),
    );
  }
}
