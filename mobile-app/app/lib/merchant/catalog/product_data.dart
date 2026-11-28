// The product editor's data, the way the web's SB.editProduct handles it (shop-admin/catalog.js). No Flutter here, so it can be tried
// with plain `dart` against the server's real JSON:
//   prepProduct   GET product's JSON (or blankProduct) as plain lists and maps the editor changes in place; the one size of a product
//                 without options holds its quantity (stock, stock0 = what it had when opened, so an order taken meanwhile isn't lost)
//   combos/syncVars  one size per combination of the options' values (up to the store's limit), the old ones kept by their values
//   saveBody      what prod-save gets: the named options only, the filled specs and fields, the pictures' paths, each saved size's stock0
import '../../core/json.dart';

Json blankProduct() => {
      'id': 0, 'name': '', 'nameEn': '', 'descr': '', 'descrEn': '', 'price': 0, 'old': 0, 'cost': 0, 'sku': '', 'unit': '', 'brand': '', 'tags': '', 'min': 1, 'max': 0, 'track': true, 'out': 'show',
      'status': 'active', 'feat': false, 'weight': 0, 'specs': <dynamic>[], 'guide': null, 'extra': <String, dynamic>{}, 'metaTitle': '', 'metaDesc': '', 'cats': <dynamic>[], 'main': 0,
      'options': <dynamic>[], 'vars': <dynamic>[], 'images': <dynamic>[], 'slug': '', 'ask': <dynamic>[], 'goes': <dynamic>[], 'video': '',
    };

List<Json> _maps(Object? v) => [for (final x in (v is List ? v : const [])) if (x is Map) Map<String, dynamic>.from(x)];
List<String> _strs(Object? v, int n) {
  final l = v is List ? v : const [];
  return [for (var i = 0; i < n; i++) i < l.length ? '${l[i] ?? ''}' : ''];
}

String varKey(List o) => o.join('|');

/// the product ready to edit, and the id of its one size when it has no options (0 = none yet)
(Json, int) prepProduct(Json d) {
  final all = _maps(d['vars']);
  final simple = all.where((v) => (v['o'] as List? ?? const []).isEmpty).firstOrNull ?? <String, dynamic>{'stock': 0};
  d['stock'] = simple.i('stock');
  d['stock0'] = simple.i('stock');
  d['vars'] = <Json>[
    for (final v in all)
      if ((v['o'] as List? ?? const []).isNotEmpty) <String, dynamic>{...v, 'o': <dynamic>[for (final x in v['o'] as List) '$x'], 'stock0': v.i('stock')}
  ];
  d['images'] = _maps(d['images']);
  d['options'] = <Json>[
    for (final o in _maps(d['options']))
      <String, dynamic>{
        'n': <dynamic>[..._strs(o['n'], 2)],
        'v': <dynamic>[for (final v in (o['v'] is List ? o['v'] as List : const [])) <dynamic>[..._strs(v is List ? v : [v], 3)]],
      }
  ];
  d['ask'] = <Json>[for (final a in _maps(d['ask'])) <String, dynamic>{...a, 'n': <dynamic>[..._strs(a['n'], 2)]}];
  d['specs'] = <List<dynamic>>[
    for (final x in (d['specs'] is List ? d['specs'] as List : const []))
      if (x is List) <dynamic>[..._strs(x, 4)]
  ];
  d['cats'] = <int>[for (final x in (d['cats'] is List ? d['cats'] as List : const [])) if (x is num) x.toInt()];
  d['goes'] = <int>[for (final x in (d['goes'] is List ? d['goes'] as List : const [])) if (x is num) x.toInt()];
  d['extra'] = d['extra'] is Map ? Map<String, dynamic>.from(d['extra'] as Map) : <String, dynamic>{};
  if (d['guide'] is! Map) d['guide'] = null;
  return (d, simple.i('id'));
}

/// the options that have values (the ones a size is made of)
List<Json> namedOptions(Json p) => [for (final o in p['options'] as List<Json>) if ((o['v'] as List).isNotEmpty) o];

/// every combination of the named options' values, in order
List<List<String>> combosOf(Json p) {
  var a = <List<String>>[[]];
  for (final o in namedOptions(p)) {
    a = [for (final x in a) for (final v in o['v'] as List) [...x, '${(v as List)[0]}']];
  }
  return a;
}

/// the web's sync(): one size per combination (at most [limit]), the old ones kept by their values
void syncVars(Json p, int limit) {
  final l = combosOf(p);
  if (l.length == 1 && l[0].isEmpty) {
    p['vars'] = <Json>[];
    return;
  }
  final old = {for (final v in p['vars'] as List<Json>) varKey(v['o'] as List): v};
  p['vars'] = <Json>[
    for (final x in l.take(limit))
      old[varKey(x)] ?? <String, dynamic>{'id': 0, 'o': <dynamic>[...x], 'price': null, 'old': null, 'cost': null, 'stock': 0, 'sku': '', 'image': '', 'active': true}
  ];
}

/// the body of prod-save (without "a")
Json saveBody(Json d) {
  final id = d.i('id');
  final vars = d['vars'] as List<Json>;
  final g = d['guide'];
  final body = <String, dynamic>{
    ...d,
    'options': [for (final o in namedOptions(d)) {'n': o['n'], 'v': o['v']}],
    'specs': [for (final x in d['specs'] as List<List<dynamic>>) if ('${x[0]}'.isNotEmpty && '${x[1]}'.isNotEmpty) x],
    'ask': [for (final a in d['ask'] as List<Json>) if ('${(a['n'] as List)[0]}'.trim().isNotEmpty) a],
    'images': [for (final x in d['images'] as List<Json>) x.s('path')],
    'vars': [
      for (final v in vars)
        {'o': v['o'], 'price': v['price'], 'old': v['old'], 'cost': v['cost'], 'stock': v['stock'], if (v.i('id') > 0) 'stock0': v['stock0'], 'sku': v['sku'], 'image': v['image'], 'active': v['active'] != false}
    ],
    'guide': g is Map && (g['rows'] as List? ?? const []).isNotEmpty ? g : null,
  };
  if (vars.isEmpty) {
    body['stock'] = d['stock'];
    if (id > 0) body['stock0'] = d['stock0'];
    body.remove('vars');
  }
  return body;
}

/// after prod-save: each size takes its id and the quantity the server has now (a second save mustn't move it again); the one size's id
int takeSaved(Json d, Json product) {
  final sv = product.ls('vars');
  for (final v in d['vars'] as List<Json>) {
    final w = sv.where((x) => varKey(x.l('o')) == varKey(v['o'] as List)).firstOrNull;
    if (w != null) {
      v['id'] = w.i('id');
      v['stock'] = v['stock0'] = w.i('stock');
    }
  }
  final one = sv.where((x) => x.l('o').isEmpty).firstOrNull;
  if (one != null) d['stock'] = d['stock0'] = one.i('stock');
  if (product.s('url').isNotEmpty) d['url'] = product.s('url');
  return one?.i('id') ?? 0;
}
