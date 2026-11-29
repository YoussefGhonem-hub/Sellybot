// «💬 كلّمه في محادثاتي» (app.js SB.talk / SB.inboxOn, InboxStart.cs): the customer's WhatsApp chat in «محادثاتي», started there when
// there's none (an old chat with that number opens instead), while the store has the inbox (me.hide) and a linked WhatsApp number
// (state.wa.linked and wa.service). The order's first line is written in the reply box for the owner to send or change.
//   POST inbox.ashx?action=start {phone} -> {ok, chan, chat}; a 400 says why not, in the server's words (BusyButton shows it)
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'common.dart';

/// SB.inboxOn: the plan has «محادثاتي» and the store's WhatsApp number is linked and paid
bool inboxOn() {
  final wa = ShopState.I.value.m('wa');
  return Me.I.can('inbox') && wa.b('linked') && wa.b('service');
}

/// the chat with [phone] (any form: 010…, +20…), then «محادثة» on top with [text] in the reply box
Future<void> talkInInbox(BuildContext context, String phone, [String text = '']) async {
  final r = asJson(await Api.I.post('inbox.ashx', {'phone': phone}, q: {'action': 'start'}));
  if (!context.mounted) return;
  unawaited(context.push(Uri(path: '/m/chat', queryParameters: {'chan': r.s('chan'), 'chat': r.s('chat'), if (text.isNotEmpty) 'text': text}).toString()));
}

/// the button itself; nothing when [inboxOn] is false
class TalkButton extends StatelessWidget {
  final String phone, text;
  const TalkButton(this.phone, {super.key, this.text = ''});
  @override
  Widget build(BuildContext context) =>
      !inboxOn() || phone.isEmpty ? const SizedBox.shrink() : BusyButton('💬 كلّمه في محادثاتي', onPressed: () => talkInInbox(context, phone, text));
}
