// «🧮 حاسبة المكسب»: the sum, the same as the web's calc.js work() (deploy/site/calc.js), so the phone and the site always agree.
// For 100 orders that come in: how many are confirmed, delivered, returned, and what one delivered order really earns.
// test/calc_test.dart checks it against numbers printed by calc.js itself.

/// the fields: key, label, what it means, unit, group (calc.js F)
const calcFields = <(String, String, String, String, String)>[
  ('p', 'سعر البيع', 'اللي الزبون بيدفعه في المنتج', 'ج.م', 'prod'),
  ('c', 'تكلفة المنتج', 'اشتريته أو صنعته بكام', 'ج.م', 'prod'),
  ('s', 'الشحن عليك', 'بتدفعه لشركة الشحن في كل أوردر بيخرج', 'ج.م', 'ship'),
  ('sx', 'الزبون بيدفع شحن', 'لو بتاخد من الزبون مصاريف شحن', 'ج.م', 'ship'),
  ('k', 'التغليف', 'الكرتونة والكيس والكارت', 'ج.م', 'ship'),
  ('r', 'المرتجع', 'اللي بتدفعه زيادة لما الأوردر يرجع', 'ج.م', 'ship'),
  ('a', 'الإعلان لكل أوردر', 'صرفت على الإعلان ÷ الأوردرات اللي جت منه', 'ج.م', 'ads'),
  ('f', 'عمولة الدفع أو المنصة', 'من اللي بيتحصّل، لو فيه', '٪', 'ads'),
  ('cf', 'نسبة التأكيد', 'من كل ١٠٠ أوردر، كام الزبون أكّده ومالغاهوش', '٪', 'rate'),
  ('dl', 'نسبة التسليم', 'من اللي اتشحن، كام اتسلّم ومارجعش', '٪', 'rate'),
  ('m', 'أوردرات في الشهر', 'كام أوردر بيجيلك في الشهر تقريبًا', 'أوردر', 'month'),
  ('fx', 'مصاريف ثابتة في الشهر', 'إيجار ومرتبات واشتراكات', 'ج.م', 'month'),
];
const calcGroups = <(String, String)>[('prod', 'المنتج'), ('ship', 'الشحن والمرتجع'), ('ads', 'الإعلان والعمولة'), ('rate', 'أوردراتك بتمشي إزاي'), ('month', 'الشهر كله')];

/// the example everyone starts from (calc.js DEF)
const calcDefaults = <String, double>{'p': 450, 'c': 180, 's': 50, 'sx': 0, 'k': 10, 'r': 30, 'a': 60, 'cf': 70, 'dl': 75, 'f': 0, 'm': 300, 'fx': 0};

const calcN = 100;

double _clamp(double v, double a, double b) => v < a ? a : (v > b ? b : v);

class CalcResult {
  final double conf, del, ret, lost, pin, rev, fee, prod, ship, retc, ads, profit, maxA;
  final double? perDel, margin, roas, beP, beD, month;
  const CalcResult({
    required this.conf, required this.del, required this.ret, required this.lost, required this.pin, required this.rev, required this.fee,
    required this.prod, required this.ship, required this.retc, required this.ads, required this.profit, required this.maxA,
    this.perDel, this.margin, this.roas, this.beP, this.beD, this.month,
  });
  bool get good => profit >= 0;
}

/// the whole sum, for 100 orders that come in (calc.js work)
CalcResult calcWork(Map<String, double> v) {
  double g(String k) => v[k] ?? calcDefaults[k]!;
  final cf = _clamp(g('cf'), 0, 100) / 100, dl = _clamp(g('dl'), 0, 100) / 100, fr = _clamp(g('f'), 0, 99) / 100;
  final conf = calcN * cf, del = conf * dl, ret = conf - del, pin = g('p') + g('sx');
  final rev = del * pin, fee = rev * fr, prod = del * g('c'), ship = conf * (g('s') + g('k')), retc = ret * g('r'), ads = calcN * g('a');
  final profit = rev - fee - prod - ship - retc - ads;
  final k = cf * (pin * (1 - fr) - g('c') + g('r'));
  return CalcResult(
    conf: conf, del: del, ret: ret, lost: calcN - conf, pin: pin, rev: rev, fee: fee, prod: prod, ship: ship, retc: retc, ads: ads, profit: profit,
    perDel: del > 0 ? profit / del : null,
    margin: rev > 0 ? profit / rev : null,
    roas: ads > 0 ? rev / ads : null,
    beP: del > 0 && fr < 1 ? (prod + ship + retc + ads) / (del * (1 - fr)) - g('sx') : null,   // the price where it's 0
    maxA: (rev - fee - prod - ship - retc) / calcN,                                            // the ad cost where it's 0
    beD: k > 0 ? (cf * (g('s') + g('k') + g('r')) + g('a')) / k : null,                         // the delivery rate where it's 0
    month: g('m') > 0 ? profit / calcN * g('m') - g('fx') : null,
  );
}

/// what if: the delivery rates (rows) and ad costs per order (columns) around the store's own (calc.js table)
(List<int>, List<int>) calcTableAxes(Map<String, double> v) {
  final rows = <int>[], cols = <int>[];
  for (final d in [-20, -10, 0, 10, 20]) {
    final x = _clamp((v['dl'] ?? 75) + d, 10, 100).round();
    if (!rows.contains(x)) rows.add(x);
  }
  for (final m in [0, .5, 1, 1.5, 2]) {
    final x = ((v['a'] ?? 60) * m).round();
    if (!cols.contains(x)) cols.add(x);
  }
  return (rows, cols.length < 3 ? [0, 25, 50, 75, 100] : cols);
}
