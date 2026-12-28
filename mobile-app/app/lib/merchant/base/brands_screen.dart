// «متاجرك»: the owner's stores in one group (brands.ashx, ShopBrands.cs). Opening another one ({a:"switch", id}) gives a cookie
// for it and the app loads everything again; «➕ متجر جديد من نفس حسابك» ({a:"new", name, slug}) when the admin turned it on.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/sales.dart';
import '../../core/session.dart';
import '../../ui/kit.dart';

class BrandsScreen extends StatefulWidget {
  const BrandsScreen({super.key});
  @override
  State<BrandsScreen> createState() => _BrandsScreenState();
}

class _BrandsScreenState extends State<BrandsScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  Future<void> _open(Json x) async {
    try {
      await Session.I.switchStore(x.i('id'));
      if (!mounted) return;
      toast(context, 'فتحنا «${x.s('name')}» ✅');
      context.go('/m/home');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _new() async {
    final r = await showModalBottomSheet<Json>(context: context, isScrollControlled: true, showDragHandle: true, builder: (_) => const _NewStore());
    if (r == null || !mounted) return;
    await _open(r);
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'متاجرك',
      body: LoadView<Json>(
        key: key,
        load: () async => asJson(await Api.I.get('brands.ashx')),
        builder: (context, d, reload) {
          final list = d.ls('list');
          final cur = list.where((x) => x.b('current')).firstOrNull, main = list.where((x) => x.b('main')).firstOrNull;
          return Items([
            // one plan for the account (ShopBrands.Ride): a second store says so only when that plan or trial is over
            if (cur != null && main != null && !cur.b('main') && d.b('mainLocked'))
              Note('«${cur.s('name')}» ماشي على باقة متجرك «${main.s('name')}»، و${main.s('plan').isEmpty ? 'التجربة خلصت' : 'الباقة خلصت'}، فالمساعد واقف في المتجرين.${noSales ? '' : ' الاشتراك والتجديد من «${main.s('name')}».'}',
                  icon: '🏪', color: s.warn, action: TextButton(onPressed: () => _open(main), child: Text('روح لـ «${main.s('name')}»'))),
            for (final x in list)
              CardBox(
                border: x.b('current') ? s.brand.withValues(alpha: .5) : null,
                onTap: x.b('current') ? null : () => _open(x),
                child: Row(children: [
                  Avatar(x.s('name')),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Row(children: [
                        Flexible(child: Text('🏪 ${x.s('name')}', style: const TextStyle(fontWeight: FontWeight.w600))),
                        if (x.b('current')) ...[const SizedBox(width: 6), Pill('مفتوح دلوقتي', color: s.brand)],
                        if (x.b('main')) ...[const SizedBox(width: 6), Pill('الأساسي', color: s.info)],
                      ]),
                      Text(
                          '${x.s('slug')} · ${x.s('plan').isEmpty ? 'من غير باقة' : x.b('planEnded') ? 'باقة ${x.s('plan')} خلصت' : 'باقة ${x.s('plan')}'}${x.s('status') == 'active' ? '' : ' · موقوف'}',
                          style: TextStyle(color: s.muted, fontSize: 12.5)),
                    ]),
                  ),
                  if (!x.b('current')) Icon(Icons.chevron_left_rounded, color: s.muted),
                ]),
              ),
            if (d.b('canAdd'))
              BusyButton('➕ متجر جديد من نفس حسابك', ghost: true, expand: true, onPressed: _new)
            else if (d.b('on') && list.length >= d.i('max'))
              Text('عندك ${fmt(d.i('max'))} متاجر، ده الحد.', style: TextStyle(color: s.muted)),
          ]);
        },
      ),
    );
  }
}

class _NewStore extends StatefulWidget {
  const _NewStore();
  @override
  State<_NewStore> createState() => _NewStoreState();
}

class _NewStoreState extends State<_NewStore> {
  final name = TextEditingController(), slug = TextEditingController();

  @override
  void dispose() {
    name.dispose();
    slug.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: EdgeInsetsDirectional.fromSTEB(16, 0, 16, 16 + MediaQuery.viewInsetsOf(context).bottom),
      child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('➕ متجر جديد من نفس حسابك', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 17)),
        const SizedBox(height: 12),
        Field(name, 'اسم المتجر'),
        const SizedBox(height: 10),
        Field(slug, 'معرّف المتجر (إنجليزي)', dir: TextDirection.ltr, hint: 'my-store'),
        const SizedBox(height: 10),
        Note('المتجر الجديد بيشتغل على باقة حسابك ورصيدها من غير اشتراك تاني، وردود المتجرين بتتحسب من نفس الرصيد. ليه بياناته ومساعده وقنواته لوحده.', color: s.info, icon: '🏪'),
        const SizedBox(height: 14),
        BusyButton('افتح المتجر', expand: true, onPressed: () async {
          final r = asJson(await Api.I.post('brands.ashx', {'a': 'new', 'name': name.text.trim(), 'slug': slug.text.trim().toLowerCase()}));
          if (context.mounted) Navigator.pop(context, {'id': r.i('id'), 'name': name.text.trim()});
        }),
      ]),
    );
  }
}
