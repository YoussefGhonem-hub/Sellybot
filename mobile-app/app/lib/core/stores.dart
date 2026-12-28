// The merchant's stores in one group (brands.ashx, ShopBrands.cs): loaded after signing in and after every switch, so the home's
// «ادخل بالمتجر التاني», the picker after signing in and «متجري»'s bar know them (../merchant/base/store_switch.dart).
import 'package:flutter/foundation.dart';

import 'api.dart';
import 'json.dart';

class Stores extends ValueNotifier<Json?> {
  Stores._() : super(null);
  static final I = Stores._();

  Future<Json?> load() async {
    try {
      value = asJson(await Api.I.get('brands.ashx'));
    } catch (_) {}
    return value;
  }

  void clear() => value = null;
  List<Json> get list => value?.ls('list') ?? const <Json>[];
  bool get many => list.length > 1;
}
