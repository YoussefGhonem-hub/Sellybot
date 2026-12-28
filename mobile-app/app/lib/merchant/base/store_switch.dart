// Where the owner sees their stores (the user, 2026-12-28: «بعد ما يعمل لوجين تظهرله بوب اب يختار هيخش بأنهي متجر، وفي الناف بار
// "ادخل بالمتجر التاني"، وفي صفحة متجري switch يبدل بالمتجر، ولو يوزر جديد زرار اعمل متجر تاني»): the picker after signing in, the
// home's top-bar button, and «متجري»'s bar. The web's shop-admin/brands.js. Switching opens the same screen again for the other store,
// so its WhatsApp, Messenger and «متجري» show that store's own things.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/session.dart';
import '../../core/stores.dart';
import '../../ui/kit.dart';

/// to another store of the group, back on the screen that was open
Future<void> openStore(BuildContext context, Json x) async {
  final here = GoRouterState.of(context).uri.toString();
  try {
    await Session.I.switchStore(x.i('id'));
    if (!context.mounted) return;
    toast(context, 'فتحنا «${x.s('name')}» ✅');
    context.go('/m/home');
    if (here != '/m/home') context.push(here);
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
  }
}

/// «هتدخل بأنهي متجر؟»
Future<void> pickStore(BuildContext context, {bool first = false}) async {
  final d = Stores.I.value ?? await Stores.I.load();
  if (d == null || !context.mounted) return;
  final list = d.ls('list');
  final x = await showModalBottomSheet<Json>(
    context: context,
    showDragHandle: true,
    isScrollControlled: true,
    builder: (ctx) {
      final s = Sb.of(ctx);
      return SafeArea(
        child: SingleChildScrollView(
          padding: const EdgeInsets.fromLTRB(16, 0, 16, 16),
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            const Text('هتدخل بأنهي متجر؟', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800)),
            const SizedBox(height: 4),
            Text(first ? 'حسابك فيه أكتر من متجر، وكل متجر ليه منتجاته وأوردراته ومساعده وربط الواتساب والفيسبوك بتاعه.' : 'كل الشاشات بتتغيّر للمتجر اللي تختاره.',
                style: TextStyle(color: s.muted, height: 1.5)),
            const SizedBox(height: 12),
            for (final x in list)
              Padding(
                padding: const EdgeInsets.only(bottom: 8),
                child: CardBox(
                  border: x.b('current') ? s.brand.withValues(alpha: .5) : null,
                  onTap: () => Navigator.pop(ctx, x),
                  child: Row(children: [
                    Avatar(x.s('name')),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text(x.s('name'), style: const TextStyle(fontWeight: FontWeight.w600)),
                        Text(x.b('current') ? 'انت فيه دلوقتي' : x.b('main') ? 'المتجر الأساسي' : 'متجر تاني من نفس الحساب', style: TextStyle(color: s.muted, fontSize: 12.5)),
                      ]),
                    ),
                  ]),
                ),
              ),
            if (d.b('canAdd')) TextButton(onPressed: () => Navigator.pop(ctx, <String, dynamic>{'new': true}), child: const Text('➕ متجر جديد من نفس حسابك')),
          ]),
        ),
      );
    },
  );
  if (x == null || !context.mounted) return;
  if (x.b('new')) {
    context.push('/m/brands');
    return;
  }
  if (!x.b('current')) await openStore(context, x);
}

/// the top bar: «ادخل بـ «الوكالة»» with two stores, «غيّر المتجر» with more; nothing for one store or an employee
class StoreSwitchButton extends StatelessWidget {
  const StoreSwitchButton({super.key});
  @override
  Widget build(BuildContext context) => ValueListenableBuilder<Json?>(
        valueListenable: Stores.I,
        builder: (context, d, _) {
          final l = d?.ls('list') ?? const <Json>[];
          if (l.length < 2 || Session.I.isStaff) return const SizedBox.shrink();
          final others = l.where((x) => !x.b('current')).toList(), one = others.length == 1 ? others.first : null;
          final label = one != null ? 'ادخل بـ «${one.s('name')}»' : 'غيّر المتجر';
          return ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 170),
            child: Tooltip(
              message: label,
              child: TextButton.icon(
                onPressed: () => one != null ? openStore(context, one) : pickStore(context),
                icon: const Icon(Icons.swap_horiz_rounded, size: 20),
                label: Text(label, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontSize: 13)),
              ),
            ),
          );
        },
      );
}

/// «متجري»: which store this is and a switch between them (top), or «اعمل متجر تاني» for one store (bottom: [single])
class StoreBar extends StatelessWidget {
  final bool single;
  const StoreBar({super.key, this.single = false});
  @override
  Widget build(BuildContext context) => ValueListenableBuilder<Json?>(
        valueListenable: Stores.I,
        builder: (context, d, _) {
          if (d == null || Session.I.isStaff) return const SizedBox.shrink();
          final l = d.ls('list'), can = d.b('canAdd'), s = Sb.of(context);
          if (single) {
            if (l.length > 1 || !can) return const SizedBox.shrink();
            return Note('عندك نشاط تاني؟ اعمله متجر لوحده من نفس حسابك، بمنتجاته ومساعده وأرقامه، وتتنقل بينهم من فوق.', icon: '🏪', color: s.info,
                action: TextButton(onPressed: () => context.push('/m/brands'), child: const Text('➕ اعمل متجر تاني')));
          }
          if (l.length < 2) return const SizedBox.shrink();
          final cur = l.where((x) => x.b('current')).firstOrNull;
          return CardBox(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text('🏪 انت في «${cur?.s('name') ?? ''}»', style: const TextStyle(fontWeight: FontWeight.w700)),
              const SizedBox(height: 8),
              Wrap(spacing: 8, runSpacing: 8, children: [
                for (final x in l) ChoiceChip(label: Text(x.s('name')), selected: x.b('current'), onSelected: x.b('current') ? null : (_) => openStore(context, x)),
                if (can) ActionChip(label: const Text('➕ متجر تاني'), onPressed: () => context.push('/m/brands')),
              ]),
            ]),
          );
        },
      );
}
