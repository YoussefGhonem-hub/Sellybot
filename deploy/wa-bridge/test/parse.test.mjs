import test from 'node:test';
import assert from 'node:assert/strict';
import { toJid, toChatId, digits, ignoredJid } from '../src/jid.mjs';
import { toEvent } from '../src/parse.mjs';

const NOW = 1764300000;
const msg = (over = {}) => ({
  key: { remoteJid: '201001234567@s.whatsapp.net', fromMe: false, id: 'ABC123', ...(over.key || {}) },
  messageTimestamp: over.ts ?? NOW - 5,
  pushName: 'Mona',
  message: over.message === undefined ? { conversation: 'عندكم المقاس ده؟' } : over.message,
});
const ev = (m, type = 'notify') => toEvent(m, { type, now: NOW });

test('chat ids: Sellybot sends digits / @c.us / @s.whatsapp.net / @lid, WhatsApp wants a jid', () => {
  assert.equal(toJid('201001234567'), '201001234567@s.whatsapp.net');
  assert.equal(toJid('+20 100 123 4567'), '201001234567@s.whatsapp.net');
  assert.equal(toJid('201001234567@c.us'), '201001234567@s.whatsapp.net');
  assert.equal(toJid('201001234567@s.whatsapp.net'), '201001234567@s.whatsapp.net');
  assert.equal(toJid('123456789012345@lid'), '123456789012345@lid');
  assert.equal(toJid('1203630@g.us'), null);           // never to a group
  assert.equal(toJid('status@broadcast'), null);
  assert.equal(toJid('12'), null);
  assert.equal(toJid(''), null);
  assert.equal(toChatId('201001234567:12@s.whatsapp.net'), '201001234567@c.us');   // a device suffix goes
  assert.equal(toChatId('99887766@lid'), '99887766@lid');
  assert.equal(digits('201001234567:3@s.whatsapp.net'), '201001234567');
  assert.equal(digits('x@lid'), null);
});

test('groups, status updates, channels and broadcast lists are ignored', () => {
  for (const j of ['1203630@g.us', 'status@broadcast', '123@newsletter', '1234@broadcast']) assert.equal(ignoredJid(j), true, j);
  assert.equal(ignoredJid('201001234567@s.whatsapp.net'), false);
  assert.equal(ev(msg({ key: { remoteJid: '1203630@g.us' } })).skip, 'ignored_chat');
  assert.equal(ev(msg({ key: { remoteJid: 'status@broadcast' } })).skip, 'ignored_chat');
});

test('a customer text becomes Wapilot-shaped payload (what WhatsAppBot.Parse reads)', () => {
  const r = ev(msg());
  assert.deepEqual(r.payload, {
    id: 'ABC123', chat_id: '201001234567@c.us', from_me: false, type: 'chat', text: 'عندكم المقاس ده؟',
    timestamp: NOW - 5, push_name: 'Mona', has_media: false,
  });
  assert.equal(r.download, false);
  assert.equal(ev(msg({ message: { extendedTextMessage: { text: 'لينك https://x' } } })).payload.text, 'لينك https://x');
});

test('a hidden number (@lid) uses the phone number WhatsApp gives next to it', () => {
  const r = ev(msg({ key: { remoteJid: '55443322110@lid', remoteJidAlt: '201009998887@s.whatsapp.net' } }));
  assert.equal(r.payload.chat_id, '201009998887@c.us');
  assert.equal(ev(msg({ key: { remoteJid: '55443322110@lid' } })).payload.chat_id, '55443322110@lid');
});

test('the owner typing on the phone is passed on as from_me (the bot steps aside)', () => {
  const r = ev(msg({ key: { fromMe: true }, message: { conversation: 'تمام هبعتهولك' } }));
  assert.equal(r.payload.from_me, true);
  assert.equal(r.payload.chat_id, '201001234567@c.us');
});

test('pictures and voice notes are fetched for the assistant; videos and files are only described', () => {
  const img = ev(msg({ message: { imageMessage: { caption: 'ده موجود؟', mimetype: 'image/jpeg', fileLength: 120000 } } }));
  assert.equal(img.payload.type, 'image'); assert.equal(img.payload.text, 'ده موجود؟'); assert.equal(img.payload.has_media, true);
  assert.equal(img.payload.media.mimetype, 'image/jpeg'); assert.equal(img.download, true);
  const big = ev(msg({ message: { imageMessage: { mimetype: 'image/jpeg', fileLength: 9 * 1024 * 1024 } } }));
  assert.equal(big.download, false);   // too big for the assistant: described, not fetched
  const ptt = ev(msg({ message: { audioMessage: { ptt: true, mimetype: 'audio/ogg; codecs=opus', seconds: 12, fileLength: 30000 } } }));
  assert.equal(ptt.payload.type, 'ptt'); assert.equal(ptt.download, true); assert.equal(ptt.payload.media.mimetype, 'audio/ogg; codecs=opus');
  assert.equal(ptt.payload.media.seconds, 12);
  const song = ev(msg({ message: { audioMessage: { mimetype: 'audio/mpeg', seconds: 200, fileLength: 3000000 } } }));
  assert.equal(song.payload.type, 'audio'); assert.equal(song.download, true);
  assert.equal(ev(msg({ message: { audioMessage: { ptt: true, mimetype: 'audio/ogg', fileLength: 8 * 1024 * 1024 } } })).download, false);   // too big
  assert.equal(ev(msg({ key: { fromMe: true }, message: { audioMessage: { ptt: true, mimetype: 'audio/ogg' } } })).download, false);   // the owner's own
  assert.equal(ev(msg({ message: { videoMessage: { mimetype: 'video/mp4' } } })).payload.type, 'video');
  assert.equal(ev(msg({ message: { documentMessage: { mimetype: 'application/pdf' } } })).payload.type, 'document');
  // a file a merchant sends Sellybot's number for their assistant: fetched with its name when Sellybot can read it
  const xl = ev(msg({ message: { documentMessage: { fileName: 'منتجاتي.xlsx', mimetype: 'application/octet-stream', fileLength: 40000, caption: 'الأسعار الجديدة' } } }));
  assert.equal(xl.payload.type, 'document'); assert.equal(xl.download, true); assert.equal(xl.payload.media.file_name, 'منتجاتي.xlsx'); assert.equal(xl.payload.text, 'الأسعار الجديدة');
  assert.equal(ev(msg({ message: { documentMessage: { fileName: 'x', mimetype: 'application/pdf', fileLength: 9000 } } })).download, true);   // the kind from its type
  assert.equal(ev(msg({ message: { documentMessage: { fileName: 'show.mp4', mimetype: 'video/mp4', fileLength: 9000 } } })).download, false);   // not a kind we read
  assert.equal(ev(msg({ message: { documentMessage: { fileName: 'big.pdf', mimetype: 'application/pdf', fileLength: 11 * 1024 * 1024 } } })).download, false);   // over 10 MB
  assert.equal(ev(msg({ key: { fromMe: true }, message: { documentMessage: { fileName: 'a.pdf', mimetype: 'application/pdf' } } })).download, false);   // the owner's own
  assert.equal(ev(msg({ message: { stickerMessage: { mimetype: 'image/webp' } } })).payload.type, 'sticker');
  // the owner's own picture from the phone is not fetched (Sellybot only notes it)
  assert.equal(ev(msg({ key: { fromMe: true }, message: { imageMessage: { mimetype: 'image/jpeg' } } })).download, false);
});

test('wrappers (disappearing, view once) are opened', () => {
  assert.equal(ev(msg({ message: { ephemeralMessage: { message: { conversation: 'سلام' } } } })).payload.text, 'سلام');
  assert.equal(ev(msg({ message: { viewOnceMessageV2: { message: { imageMessage: { mimetype: 'image/png' } } } } })).payload.type, 'image');
});

test('reactions, edits, deletes, polls and empty messages are skipped', () => {
  assert.equal(ev(msg({ message: { reactionMessage: { text: '👍' } } })).skip, 'system');
  assert.equal(ev(msg({ message: { protocolMessage: { type: 0 } } })).skip, 'system');
  assert.equal(ev(msg({ message: { editedMessage: { message: { conversation: 'x' } } } })).skip, 'system');
  assert.equal(ev(msg({ message: { pollUpdateMessage: {} } })).skip, 'system');
  assert.equal(ev(msg({ message: null })).skip, 'empty');
  assert.equal(ev({ key: {} }).skip, 'empty');
  // not readable yet (a new contact, a chat from an ad): its content comes later with the same id
  assert.equal(ev({ ...msg({ message: null }), messageStubType: 2, messageStubParameters: ['Message absent from node'] }).skip, 'pending');
});

test('old messages are not answered: offline ones up to 15 minutes, live ones up to a day', () => {
  assert.equal(ev(msg({ ts: NOW - 14 * 60 }), 'append').payload.id, 'ABC123');
  assert.equal(ev(msg({ ts: NOW - 16 * 60 }), 'append').skip, 'old');
  assert.equal(ev(msg({ ts: NOW - 23 * 3600 }), 'notify').payload.id, 'ABC123');
  assert.equal(ev(msg({ ts: NOW - 25 * 3600 }), 'notify').skip, 'old');
  // a Long-like timestamp (protobuf) works too
  assert.equal(ev(msg({ ts: { toNumber: () => NOW - 1 } })).payload.timestamp, NOW - 1);
});

test('a cart or a product from the WhatsApp catalog becomes words the assistant answers (it was dropped before)', () => {
  const cart = ev(msg({ message: { orderMessage: { orderId: '987', token: 'T0K', itemCount: 1, orderTitle: 'تجربة مجانية شهر', totalAmount1000: { toNumber: () => 850000 }, totalCurrencyCode: 'EGP', thumbnail: new Uint8Array(3) } } }));
  assert.equal(cart.payload.type, 'chat'); assert.equal(cart.payload.has_media, false); assert.equal(cart.download, false);
  assert.equal(cart.payload.text, '🛒 سلة من كتالوج الواتساب (1 منتج):\n- تجربة مجانية شهر\nالإجمالي: 850 EGP');
  assert.deepEqual({ id: cart.order.id, token: cart.order.token }, { id: '987', token: 'T0K' });
  assert.equal(JSON.stringify(cart.payload).includes('T0K'), false);   // the token stays in the bridge
  const free = ev(msg({ message: { orderMessage: { orderId: '9', itemCount: 3, message: 'عايزهم بكرة' } } }));
  assert.equal(free.payload.text, '🛒 سلة من كتالوج الواتساب (3 منتجات):\n- (واتساب مابعتش أسماء المنتجات)\nكلام الزبون: عايزهم بكرة');
  assert.equal(free.order, undefined);   // no token: nothing to ask WhatsApp
  const prod = ev(msg({ message: { productMessage: { product: { title: 'تيشيرت أسود', priceAmount1000: 250000, currencyCode: 'EGP', description: 'قطن' }, body: 'متاح L؟' } } }));
  assert.equal(prod.payload.text, '🛍️ منتج من كتالوج الواتساب: تيشيرت أسود — 250 EGP\nقطن\nكلام الزبون: متاح L؟');
});

test('a first message from a click-to-WhatsApp ad says which ad (the text alone is WhatsApp\'s ready «هذا» line)', () => {
  const ready = 'مرحبًا! هل يمكنني الحصول على مزيد من المعلومات حول هذا؟';
  const ad = ev(msg({ message: { extendedTextMessage: { text: ready, contextInfo: { externalAdReply: { title: 'ردود آلية على الواتساب', body: 'جرّب Sellybot 7 أيام ببلاش', sourceType: 'ad', sourceUrl: 'https://fb.me/x', thumbnail: new Uint8Array(3) } } } } }));
  assert.equal(ad.payload.text, ready + '\n\n📣 جاي من إعلان: «ردود آلية على الواتساب»\nجرّب Sellybot 7 أيام ببلاش');
  const bare = ev(msg({ message: { extendedTextMessage: { text: ready, contextInfo: { externalAdReply: {} } } } }));
  assert.equal(bare.payload.text, ready + '\n\n📣 جاي من إعلان');
  const plain = ev(msg({ message: { extendedTextMessage: { text: 'تمام', contextInfo: { quotedMessage: { conversation: 'x' } } } } }));
  assert.equal(plain.payload.text, 'تمام');
});

test('a long pasted text arrives whole up to 20000 letters (2026-12-24: 4000 cut a merchant\'s data)', () => {
  const long = 'معلومة '.repeat(3000);   // 21000 letters
  const e = ev(msg({ message: { conversation: long } }));
  assert.equal(e.payload.text.length, 20000);
  assert.ok(e.payload.text.length > 4000);
});
