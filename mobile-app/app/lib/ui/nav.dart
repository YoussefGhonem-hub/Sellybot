// Routes shared by the router and the merchant's feature folders (lib/merchant/*/routes.dart):
//   rootKey: the app's top navigator; a screen pushed there covers the bottom bar and gets a back button by itself
//   mTop('/m/orders/:id', (s) => OrderScreen(id: idOf(s))): such a screen
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

final rootKey = GlobalKey<NavigatorState>();

GoRoute mTop(String path, Widget Function(GoRouterState s) b) => GoRoute(path: path, parentNavigatorKey: rootKey, builder: (_, s) => b(s));

/// a number from the path (/m/orders/:id), 0 when missing
int idOf(GoRouterState s, [String k = 'id']) => int.tryParse(s.pathParameters[k] ?? '') ?? 0;

/// a query parameter (/m/orders?st=pay), [or] when missing
String qp(GoRouterState s, String k, [String or = '']) => s.uri.queryParameters[k] ?? or;
