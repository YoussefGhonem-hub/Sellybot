// The merchant app: phase 7 («متجري»: المنتجات والأقسام). See ../../../../MERCHANT-PHASES.md.
//   /m/products?st=<filter>        the list (st: active, hidden, low, out, nopic)
//   /m/products/excel              «المنتجات في Excel»
//   /m/products/move               «نقل منتجات من متجر قديم»
//   /m/products/translate          «ترجمة المنتجات»
//   /m/products/:id                one product (0 = a new one)
//   /m/categories                  the categories
//   /m/categories/ai               «✨ رتّب منتجاتك في أقسام»
//   /m/categories/:id/products     a category's products in order, and the pinned ones
//   /m/categories/:id?parent=<id>  one category (0 = a new one, under [parent] when given)
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/nav.dart';
import 'categories_screen.dart';
import 'excel_screen.dart';
import 'product_screen.dart';
import 'products_screen.dart';
import 'translate_screen.dart';

/// this folder's screens on top of the bar (mTop from ../../ui/nav.dart)
final catalogRoutes = <RouteBase>[
  mTop('/m/products', (s) => ProductsScreen(st: qp(s, 'st'))),
  mTop('/m/products/excel', (s) => const ExcelScreen()),
  mTop('/m/products/move', (s) => const MoveScreen()),
  mTop('/m/products/translate', (s) => const TranslateScreen()),
  mTop('/m/products/:id', (s) => ProductScreen(key: ValueKey('p${idOf(s)}'), id: idOf(s))),
  mTop('/m/categories', (s) => const CategoriesScreen()),
  mTop('/m/categories/ai', (s) => const CatsAiScreen()),
  mTop('/m/categories/:id/products', (s) => CatProductsScreen(id: idOf(s))),
  mTop('/m/categories/:id', (s) => CategoryScreen(id: idOf(s), parent: int.tryParse(qp(s, 'parent')) ?? 0)),
];
