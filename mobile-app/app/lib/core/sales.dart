// The stores' rules on selling inside a phone app:
//   - Apple 3.1.1: an iPhone app may sell a digital subscription only through Apple's own in-app purchase.
//   - Google Play's Payments policy: an app from Google Play may sell digital services only through Google Play's billing,
//     and may not send the user to pay another way.
// Sellybot's plans, extra messages, the WhatsApp service, «متجري»'s rent and «فكّر معانا»'s tokens are paid by transfer
// (InstaPay and the like), so on the phone the app sells nothing: no plan cards or prices, no request form, no
// «جدّد» / «اشترك» / «فعّل» / «اشحن» buttons, and no words that send the owner to pay. It still shows the plan, its dates,
// the usage and the balance (both stores allow showing what was bought elsewhere). Paying stays on the website.
import 'dart:io';

import 'package:flutter/foundation.dart';

/// true on iPhone and Android: hide every way to buy
final bool noSales = !kIsWeb && (Platform.isIOS || Platform.isAndroid);

/// the line that takes a hidden sale's place on the phone
const planInfo = 'تفاصيل باقتك واستهلاكك في «باقتي».';
