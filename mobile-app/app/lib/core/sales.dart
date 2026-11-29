// Apple's rule 3.1.1: an iPhone app may sell a digital subscription only through Apple's own in-app purchase. Sellybot's plans,
// extra messages, the WhatsApp service and «متجري»'s rent are paid by transfer (InstaPay and the like), so on iPhone the app
// sells nothing: no plan cards or prices, no request form, no «جدّد» / «اشترك» / «فعّل» buttons, and no words that send the
// owner to pay. It still shows the plan, its dates and the usage (Apple allows showing what was bought elsewhere).
// Android is unchanged.
import 'dart:io';

import 'package:flutter/foundation.dart';

/// true on iPhone: hide every way to buy
final bool noSales = !kIsWeb && Platform.isIOS;

/// the line that takes a hidden sale's place on iPhone
const planInfo = 'تفاصيل باقتك واستهلاكك في «باقتي».';
