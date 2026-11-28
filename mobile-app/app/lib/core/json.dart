// Safe reading of the server's JSON (a missing key or a wrong type gives an empty value, never a crash):
//   m.s('name')  m.i('id')  m.n('price')  m.b('ok')  m.m('plan')  m.ls('items')  m.l('tags')
typedef Json = Map<String, dynamic>;

extension JsonRead on Map {
  String s(String k, [String or = '']) {
    final v = this[k];
    if (v == null) return or;
    if (v is String) return v;
    if (v is num || v is bool) return v.toString();
    return or;
  }

  int i(String k, [int or = 0]) {
    final v = this[k];
    if (v is int) return v;
    if (v is num) return v.round();
    if (v is String) return int.tryParse(v) ?? double.tryParse(v)?.round() ?? or;
    if (v is bool) return v ? 1 : 0;
    return or;
  }

  double n(String k, [double or = 0]) {
    final v = this[k];
    if (v is num) return v.toDouble();
    if (v is String) return double.tryParse(v) ?? or;
    return or;
  }

  bool b(String k, [bool or = false]) {
    final v = this[k];
    if (v is bool) return v;
    if (v is num) return v != 0;
    if (v is String) return v == 'true' || v == '1';
    return or;
  }

  bool has(String k) => this[k] != null;

  Json m(String k) {
    final v = this[k];
    if (v is Map) return v.map((a, b) => MapEntry(a.toString(), b));
    return <String, dynamic>{};
  }

  Json? mOrNull(String k) {
    final v = this[k];
    return v is Map ? v.map((a, b) => MapEntry(a.toString(), b)) : null;
  }

  List l(String k) {
    final v = this[k];
    return v is List ? v : const [];
  }

  List<Json> ls(String k) => l(k).whereType<Map>().map((e) => e.map((a, b) => MapEntry(a.toString(), b))).toList();

  List<String> ss(String k) => l(k).map((e) => e?.toString() ?? '').toList();
}

Json asJson(dynamic v) => v is Map ? v.map((a, b) => MapEntry(a.toString(), b)) : <String, dynamic>{};
