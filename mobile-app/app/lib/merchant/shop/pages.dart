// /m/shop-pages: «الصفحات» (app.js V.pages): the pages the law asks for (returns, privacy, terms, contact) ready to edit, and the owner's own.
// The setup step «راجع صفحة الاستبدال والاسترجاع» is done once the returns page is saved (ShopOwner.SavePage sets returnsSeen).
//   state.pages: [{id, slug, kind, title, titleEn, body, bodyEn, hidden, inMenu, inFooter}]
//   POST {a: page-save {id, title, titleEn, body, bodyEn, hidden, inMenu, inFooter} | page-del {id}} → {state}
//   10 a page (PagedList, the web's pager; the user, 2026-12-13); a saved page keeps the page it's on
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../catalog/paged_list.dart';
import 'common.dart';

class PagesScreen extends StatelessWidget {
  const PagesScreen({super.key});
  @override
  Widget build(BuildContext context) => SbPage(
        title: 'صفحات المتجر',
        fab: FloatingActionButton.extended(onPressed: () => openPage(context, const _PageEdit(page: {})), icon: const Icon(Icons.add_rounded), label: const Text('صفحة جديدة')),
        body: StateView(
          fresh: true,
          builder: (context, st) {
            final s = Sb.of(context);
            final seen = st.m('settings').b('returnsSeen');
            return Items([
              const Hint('القانون بيطلب صفحات الاستبدال والخصوصية والشروط، فجهّزناهالك. راجعها وعدّلها على شغلك.'),
              PagedList(
                items: st.ls('pages'),
                gap: 12,
                newFirst: false,
                say: (n) => '${fmt(n)} صفحة',
                row: (context, p) => CardBox(
                  onTap: () => openPage(context, _PageEdit(page: p)),
                  child: Opacity(
                    opacity: p.b('hidden') ? .55 : 1,
                    child: Row(children: [
                      Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text(p.s('title'), style: const TextStyle(fontWeight: FontWeight.w600)),
                          Text('/page/${p.s('slug')}', textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12.5)),
                        ]),
                      ),
                      if (p.s('kind') == 'returns' && !seen) Padding(padding: const EdgeInsetsDirectional.only(end: 6), child: Pill('راجعها', color: s.warn)),
                      if (p.b('hidden')) Padding(padding: const EdgeInsetsDirectional.only(end: 6), child: Pill('مخفية', color: s.muted)),
                      IconButton(tooltip: 'افتحها', icon: const Icon(Icons.open_in_new_rounded, size: 20), onPressed: () => openUrl(context, '${st.s('url')}/page/${p.s('slug')}')),
                    ]),
                  ),
                ),
              ),
            ]);
          },
        ),
      );
}

class _PageEdit extends StatefulWidget {
  final Json page;
  const _PageEdit({required this.page});
  @override
  State<_PageEdit> createState() => _PageEditState();
}

class _PageEditState extends State<_PageEdit> {
  late final p = widget.page;
  late final title = TextEditingController(text: p.s('title'));
  late final titleEn = TextEditingController(text: p.s('titleEn'));
  late final body = TextEditingController(text: p.s('body'));
  late final bodyEn = TextEditingController(text: p.s('bodyEn'));
  late bool inFooter = p['inFooter'] != false;
  late bool hidden = p.b('hidden');
  bool dirty = false;

  bool get must => const ['returns', 'contact', 'terms', 'privacy'].contains(p.s('kind'));

  void mark() {
    if (!dirty) setState(() => dirty = true);
  }

  Future<void> save() async {
    await shopPost('page-save', {
      ...p,
      'id': p.i('id'),
      'title': title.text.trim(),
      'titleEn': titleEn.text.trim(),
      'body': body.text,
      'bodyEn': bodyEn.text,
      'inFooter': inFooter,
      'hidden': hidden,
      'inMenu': p.b('inMenu'),
    });
    if (!mounted) return;
    dirty = false;
    toast(context, 'اتحفظ ✅');
    Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) {
    final en = ShopState.I.en;
    final id = p.i('id');
    return LeaveGuard(
      dirty: dirty,
      child: SbPage(
        title: id > 0 ? p.s('title') : 'صفحة جديدة',
        actions: [
          if (id > 0 && p.s('kind') == 'custom')
            IconButton(
              tooltip: 'امسحها',
              icon: const Icon(Icons.delete_outline_rounded),
              onPressed: () async {
                if (!await confirm(context, title: 'تمسح الصفحة دي؟', ok: 'امسحها', danger: true)) return;
                try {
                  await shopPost('page-del', {'id': id});
                  if (context.mounted) Navigator.pop(context);
                } catch (e) {
                  if (context.mounted) toast(context, errText(e), error: true);
                }
              },
            ),
        ],
        body: Items([
          Field(title, 'العنوان (مطلوب)', maxLength: 100, onChanged: (_) => mark()),
          if (en) Field(titleEn, 'العنوان بالإنجليزي', maxLength: 100, dir: TextDirection.ltr, onChanged: (_) => mark()),
          Field(body, 'الكلام', helper: 'سطر يبدأ بـ ## بيبقى عنوان، وسطر يبدأ بـ - بيبقى نقطة في قايمة.', onChanged: (_) => mark()),
          if (en) Field(bodyEn, 'الكلام بالإنجليزي', dir: TextDirection.ltr, onChanged: (_) => mark()),
          if (must)
            const Hint('الصفحة دي مطلوبة قانونًا، فبتفضل ظاهرة في آخر المتجر.')
          else ...[
            SwitchRow(title: 'تظهر في آخر المتجر', value: inFooter, onChanged: (v) => setState(() {
                  inFooter = v;
                  dirty = true;
                })),
            SwitchRow(title: 'مخفية عن الزباين', value: hidden, onChanged: (v) => setState(() {
                  hidden = v;
                  dirty = true;
                })),
          ],
          BusyButton('احفظ', expand: true, onPressed: save),
        ]),
      ),
    );
  }
}
