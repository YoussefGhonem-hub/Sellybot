// /m/shop-blog: «المدونة» (desk.js V.blog): simple articles that bring customers from Google; the first one shows «المدونة» in the store.
//   GET ?a=posts → {list: [{id, slug, title, im, at (unix seconds), hidden}]} · ?a=post&id= → {id, title, titleEn, body, bodyEn, im, ps, hidden}
//   POST {a: post-save {...post, ps} | post-del {id}} → {list}
// 10 articles a page (PagedRows; the user, 2026-12-13): an edit stays on its page, a new article (it comes first) goes back to page 1.
// Picking the products under an article (SB.prods) is kept as it is here and changed from the computer.
import 'package:material_ui/material_ui.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'paged_rows.dart';

class BlogScreen extends StatefulWidget {
  const BlogScreen({super.key});
  @override
  State<BlogScreen> createState() => _BlogScreenState();
}

class _BlogScreenState extends State<BlogScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  Future<Json> load() async {
    await ShopState.I.ensure();
    return shopGet('posts');
  }

  Future<void> edit(int id) async {
    Json x;
    try {
      x = id > 0 ? await shopGet('post', {'id': '$id'}) : {'id': 0, 'title': '', 'titleEn': '', 'body': '', 'bodyEn': '', 'im': '', 'ps': <int>[], 'hidden': false};
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
      return;
    }
    if (!mounted) return;
    await openPage(context, _PostEdit(post: x));
    key.currentState?.reload();
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'المدونات',
        fab: FloatingActionButton.extended(onPressed: () => edit(0), icon: const Icon(Icons.add_rounded), label: const Text('مقال جديد')),
        body: LoadView<Json>(
          key: key,
          load: load,
          builder: (context, o, reload) {
            final s = Sb.of(context);
            final l = o.ls('list');
            final url = ShopState.I.value.s('url');
            return Items([
              const Hint('مقالات بسيطة تجيب زباين من جوجل: إزاي تختاري المقاس، أفكار هدايا، طريقة الاستخدام. أول مقال ينشر «المدونة» في متجرك.'),
              if (l.isEmpty)
                const EmptyState('لسه مفيش مقالات.', icon: '✍️')
              else
                PagedRows<Json>(
                  items: l,
                  say: (n) => plural(n, 'مقال واحد', 'مقالين', 'مقالات', 'مقال'),
                  row: (context, x) => CardBox(
                  onTap: () => edit(x.i('id')),
                  child: Opacity(
                    opacity: x.b('hidden') ? .55 : 1,
                    child: Row(children: [
                      Container(
                        width: 52,
                        height: 52,
                        clipBehavior: Clip.antiAlias,
                        decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(10)),
                        child: x.s('im').isEmpty ? Icon(Icons.image_outlined, color: s.muted) : Image.network(ShopState.I.img(x.s('im')), fit: BoxFit.cover, errorBuilder: (_, _, _) => const SizedBox()),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text(x.s('title'), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
                          Text(x.i('at') > 0 ? date(DateTime.fromMillisecondsSinceEpoch(x.i('at') * 1000).toIso8601String()) : '', style: TextStyle(color: s.muted, fontSize: 12.5)),
                        ]),
                      ),
                      if (x.b('hidden')) Pill('مخفي', color: s.muted),
                      IconButton(tooltip: 'افتحه', icon: const Icon(Icons.open_in_new_rounded, size: 20), onPressed: () => openUrl(context, '$url/blog/${x.s('slug')}')),
                    ]),
                  ),
                  ),
                ),
            ]);
          },
        ),
      );
}

class _PostEdit extends StatefulWidget {
  final Json post;
  const _PostEdit({required this.post});
  @override
  State<_PostEdit> createState() => _PostEditState();
}

class _PostEditState extends State<_PostEdit> {
  late final x = Map<String, dynamic>.of(widget.post);
  late final title = TextEditingController(text: x.s('title'));
  late final titleEn = TextEditingController(text: x.s('titleEn'));
  late final body = TextEditingController(text: x.s('body'));
  late final bodyEn = TextEditingController(text: x.s('bodyEn'));
  late bool hidden = x.b('hidden');
  bool dirty = false, uploading = false;

  void mark() {
    if (!dirty) setState(() => dirty = true);
  }

  Future<void> upload() async {
    final p = await pickImage(context, maxSide: 1600);
    if (p == null || !mounted) return;
    setState(() => uploading = true);
    try {
      final im = await uploadPicture(p, alt: title.text.trim().isEmpty ? x.s('title') : title.text.trim());
      setState(() {
        x['im'] = im.s('path');
        dirty = true;
      });
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => uploading = false);
    }
  }

  Future<void> save() async {
    await shopPost('post-save', {...x, 'title': title.text.trim(), 'titleEn': titleEn.text.trim(), 'body': body.text, 'bodyEn': bodyEn.text, 'hidden': hidden, 'ps': x.l('ps')});
    if (!mounted) return;
    dirty = false;
    toast(context, 'اتحفظ ✅');
    Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) {
    final en = ShopState.I.en;
    final id = x.i('id');
    return LeaveGuard(
      dirty: dirty,
      child: SbPage(
        title: id > 0 ? 'تعديل المقال' : 'مقال جديد',
        actions: [
          if (id > 0)
            IconButton(
              tooltip: 'امسحه',
              icon: const Icon(Icons.delete_outline_rounded),
              onPressed: () async {
                if (!await confirm(context, title: 'تمسح المقال ده؟', ok: 'امسحه', danger: true)) return;
                try {
                  await shopPost('post-del', {'id': id});
                  if (context.mounted) Navigator.pop(context);
                } catch (e) {
                  if (context.mounted) toast(context, errText(e), error: true);
                }
              },
            ),
        ],
        body: Items([
          ImageBox(path: x.s('im'), title: 'صورة المقال', wide: true, busy: uploading, onUpload: upload, onRemove: () => setState(() {
                x['im'] = '';
                dirty = true;
              })),
          Field(title, 'العنوان (مطلوب)', maxLength: 140, onChanged: (_) => mark()),
          if (en) Field(titleEn, 'العنوان بالإنجليزي', maxLength: 140, dir: TextDirection.ltr, onChanged: (_) => mark()),
          Field(body, 'المقال', helper: 'سطر يبدأ بـ ## بيبقى عنوان، وسطر يبدأ بـ - بيبقى نقطة.', onChanged: (_) => mark()),
          if (en) Field(bodyEn, 'المقال بالإنجليزي', dir: TextDirection.ltr, onChanged: (_) => mark()),
          Hint('منتجات تظهر تحت المقال: ${fmt(x.l('ps').length)}'),
          const DeskNote('اختيار المنتجات اللي تحت المقال.'),
          SwitchRow(title: 'مخفي عن الزباين', value: hidden, onChanged: (v) => setState(() {
                hidden = v;
                dirty = true;
              })),
          BusyButton('احفظ', expand: true, onPressed: save),
        ]),
      ),
    );
  }
}
