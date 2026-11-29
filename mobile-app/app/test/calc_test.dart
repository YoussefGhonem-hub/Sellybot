// «🧮 حاسبة المكسب»: the phone's sum (lib/merchant/stats/calc.dart) must give what the site's calc.js gives.
// The expected numbers were printed by calc.js work() itself (D:\sellystore-work\stats-harness\calc-ref.cjs).
import 'package:flutter_test/flutter_test.dart';
import 'package:sellybot/merchant/stats/calc.dart';

void main() {
  // (the changes from the example, what calc.js printed)
  final cases = <(Map<String, double>, Map<String, double?>)>[
    ({}, {'conf': 70, 'del': 52.5, 'ret': 17.5, 'rev': 23625, 'fee': 0, 'prod': 9450, 'ship': 4200, 'retc': 525, 'ads': 6000, 'profit': 3450, 'perDel': 65.714286, 'margin': 0.146032, 'roas': 3.9375, 'beP': 384.285714, 'maxA': 94.5, 'beD': 0.585714, 'month': 10350}),
    ({'a': 250, 'dl': 50}, {'conf': 70, 'del': 35, 'ret': 35, 'rev': 15750, 'fee': 0, 'prod': 6300, 'ship': 4200, 'retc': 1050, 'ads': 25000, 'profit': -20800, 'perDel': -594.285714, 'margin': -1.320635, 'roas': 0.63, 'beP': 1044.285714, 'maxA': 42, 'beD': 1.490476, 'month': -62400}),
    ({'sx': 30, 'f': 3, 'fx': 5000, 'm': 800}, {'conf': 70, 'del': 52.5, 'ret': 17.5, 'rev': 25200, 'fee': 756, 'prod': 9450, 'ship': 4200, 'retc': 525, 'ads': 6000, 'profit': 4269, 'perDel': 81.314286, 'margin': 0.169405, 'roas': 4.2, 'beP': 366.170839, 'maxA': 102.69, 'beD': 0.556763, 'month': 29152}),
    ({'cf': 100, 'dl': 100, 'a': 0}, {'conf': 100, 'del': 100, 'ret': 0, 'rev': 45000, 'fee': 0, 'prod': 18000, 'ship': 6000, 'retc': 0, 'ads': 0, 'profit': 21000, 'perDel': 210, 'margin': 0.466667, 'roas': null, 'beP': 240, 'maxA': 210, 'beD': 0.3, 'month': 63000}),
    ({'cf': 10, 'dl': 10, 'a': 400}, {'conf': 10, 'del': 1, 'ret': 9, 'rev': 450, 'fee': 0, 'prod': 180, 'ship': 600, 'retc': 270, 'ads': 40000, 'profit': -40600, 'perDel': -40600, 'margin': -90.222222, 'roas': 0.01125, 'beP': 41050, 'maxA': -6, 'beD': 13.633333, 'month': -121800}),
    ({'p': 120, 'c': 150}, {'conf': 70, 'del': 52.5, 'ret': 17.5, 'rev': 6300, 'fee': 0, 'prod': 7875, 'ship': 4200, 'retc': 525, 'ads': 6000, 'profit': -12300, 'perDel': -234.285714, 'margin': -1.952381, 'roas': 1.05, 'beP': 354.285714, 'maxA': -63, 'beD': null, 'month': -36900}),
  ];

  double? pick(CalcResult o, String k) => switch (k) {
        'conf' => o.conf, 'del' => o.del, 'ret' => o.ret, 'rev' => o.rev, 'fee' => o.fee, 'prod' => o.prod, 'ship' => o.ship, 'retc' => o.retc,
        'ads' => o.ads, 'profit' => o.profit, 'perDel' => o.perDel, 'margin' => o.margin, 'roas' => o.roas, 'beP' => o.beP, 'maxA' => o.maxA,
        'beD' => o.beD, 'month' => o.month, _ => throw ArgumentError(k),
      };

  for (final (change, want) in cases) {
    test('the same as calc.js: ${change.isEmpty ? 'the example' : change}', () {
      final o = calcWork({...calcDefaults, ...change});
      want.forEach((k, w) {
        final got = pick(o, k);
        if (w == null) {
          expect(got, isNull, reason: k);
        } else {
          expect(got, closeTo(w, 1e-5), reason: k);
        }
      });
    });
  }

  test('the what-if table: around the store\'s own delivery rate and ad cost', () {
    final (rows, cols) = calcTableAxes({...calcDefaults});
    expect(rows, [55, 65, 75, 85, 95]);
    expect(cols, [0, 30, 60, 90, 120]);
    final (r2, c2) = calcTableAxes({...calcDefaults, 'dl': 95, 'a': 0});
    expect(r2, [75, 85, 95, 100]);
    expect(c2, [0, 25, 50, 75, 100]);
  });
}
