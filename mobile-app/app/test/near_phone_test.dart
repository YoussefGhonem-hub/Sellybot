import 'package:flutter_test/flutter_test.dart';
import 'package:sellybot/merchant/money/common.dart';

void main() {
  const pay = '01229391155';
  test('our transfer number, also with a digit more, less or wrong', () {
    for (final x in ['01229391155', '012293911550', '201229391155', '1229391155', '0122939115', '01229391156', '00201229391155']) {
      expect(refPhoneWhy(x, pay), isNotNull, reason: x);
    }
  });
  test('real references pass', () {
    for (final x in ['026647308681', '026708831096', '026873222640', '145995311905', '539367400612', 'ABC123456']) {
      expect(refPhoneWhy(x, pay), isNull, reason: x);
    }
  });
}
