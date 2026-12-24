// A message from Baileys' "messages.upsert" -> the body Sellybot's webhook reads (WhatsAppBot.Parse in WhatsApp.cs reads
// Wapilot's v2 shape: { event, instance_id, payload: { id, chat_id, from_me, type, text, media: { url, mimetype } } }).
// Pure: no WhatsApp, no network. The session adds media.url after it has fetched a picture or a voice note.
import { ignoredJid, toChatId, isLid, digits } from './jid.mjs';

export const MAX_DOWNLOAD = 5 * 1024 * 1024;   // the assistant's limit for one picture (a 10-minute voice note is ~2 MB)
export const MAX_DOC = 10 * 1024 * 1024;       // a file a merchant sends Sellybot's number for their assistant's data (the site's own limit)
// the files Sellybot reads (Extract.cs, ShopExcel.cs): fetched like pictures; any other file is only described
export const DOC_EXT = new Set(['pdf', 'docx', 'xlsx', 'csv', 'txt', 'md', 'xls', 'doc']);
export const docExt = (name, mime) => {
  const e = (/\.([A-Za-z0-9]{1,5})$/.exec(String(name || '')) || [])[1];
  if (e && DOC_EXT.has(e.toLowerCase())) return e.toLowerCase();
  return ({ 'application/pdf': 'pdf', 'text/csv': 'csv', 'text/comma-separated-values': 'csv', 'text/plain': 'txt', 'text/markdown': 'md',
    'application/vnd.openxmlformats-officedocument.wordprocessingml.document': 'docx', 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet': 'xlsx',
    'application/vnd.ms-excel': 'xls', 'application/msword': 'doc' })[String(mime || '').split(';')[0].trim().toLowerCase()] || '';
};
const OFFLINE_MAX_AGE = 15 * 60;              // delivered after a reconnect: still answered if this recent
const LIVE_MAX_AGE = 24 * 3600;

const WRAPPERS = ['ephemeralMessage', 'viewOnceMessage', 'viewOnceMessageV2', 'viewOnceMessageV2Extension',
  'documentWithCaptionMessage', 'deviceSentMessage', 'groupMentionedMessage', 'futureProofMessage'];
const SYSTEM = new Set(['protocolMessage', 'reactionMessage', 'encReactionMessage', 'pollUpdateMessage', 'pollCreationMessage',
  'pollCreationMessageV2', 'pollCreationMessageV3', 'editedMessage', 'keepInChatMessage', 'pinInChatMessage', 'callLogMesssage',
  'bcallMessage', 'requestPhoneNumberMessage', 'encEventResponseMessage', 'eventMessage', 'albumMessage', 'associatedChildMessage']);
const NOISE = new Set(['senderKeyDistributionMessage', 'messageContextInfo']);
const TYPES = {
  conversation: 'chat', extendedTextMessage: 'chat', buttonsResponseMessage: 'chat', listResponseMessage: 'chat',
  templateButtonReplyMessage: 'chat', interactiveResponseMessage: 'chat',
  orderMessage: 'chat', productMessage: 'chat',   // a cart / one product from the WhatsApp catalog: turned into words (cartText)
  imageMessage: 'image', videoMessage: 'video', ptvMessage: 'video', audioMessage: 'audio', documentMessage: 'document', stickerMessage: 'sticker',
  locationMessage: 'location', liveLocationMessage: 'location', contactMessage: 'vcard', contactsArrayMessage: 'vcard',
};

export const num = v => (v == null ? 0 : typeof v === 'number' ? v : typeof v.toNumber === 'function' ? v.toNumber() : Number(v) || 0);

export function unwrap(content) {
  let c = content;
  for (let i = 0; i < 5 && c; i++) {
    const w = WRAPPERS.find(k => c[k] && c[k].message);
    if (!w) break;
    c = c[w].message;
  }
  return c;
}

function textOf(c, kind) {
  const x = c[kind] || {};
  switch (kind) {
    case 'conversation': return typeof c.conversation === 'string' ? c.conversation : '';
    case 'extendedTextMessage': return x.text || '';
    case 'imageMessage': case 'videoMessage': case 'documentMessage': case 'ptvMessage': return x.caption || '';
    case 'buttonsResponseMessage': return x.selectedDisplayText || x.selectedButtonId || '';
    case 'listResponseMessage': return x.title || (x.singleSelectReply && x.singleSelectReply.selectedRowId) || '';
    case 'templateButtonReplyMessage': return x.selectedDisplayText || x.selectedId || '';
    case 'interactiveResponseMessage': return (x.body && x.body.text) || '';
    case 'orderMessage': return cartText(x);
    case 'productMessage': return productText(x);
    default: return '';
  }
}

const clip = (s, n) => { s = String(s || '').replace(/\s+/g, ' ').trim(); return s.length > n ? s.slice(0, n) + '…' : s; };
const money = (v1000, cur) => { const v = num(v1000) / 1000; return v > 0 ? `${Math.round(v * 100) / 100} ${cur || ''}`.trim() : ''; };

// A cart the customer sent from the store's WhatsApp catalog («View received cart»), in words the assistant and the owner read.
// details: what sock.getOrderDetails gave (names + quantities); without it only the cart's title and count.
export function cartText(o, details) {
  o = o || {};
  const items = ((details && details.products) || []).filter(p => p && p.name);
  const count = num(o.itemCount) || items.reduce((a, p) => a + (num(p.quantity) || 1), 0);
  const lines = [`🛒 سلة من كتالوج الواتساب${count ? ` (${count} ${count === 1 ? 'منتج' : 'منتجات'})` : ''}:`];
  if (items.length) for (const p of items.slice(0, 20)) lines.push(`- ${clip(p.name, 120)}${num(p.quantity) > 1 ? ` × ${num(p.quantity)}` : ''}`);
  else if (o.orderTitle) lines.push(`- ${clip(o.orderTitle, 160)}`);
  else lines.push('- (واتساب مابعتش أسماء المنتجات)');
  const total = money(o.totalAmount1000, o.totalCurrencyCode);
  if (total) lines.push(`الإجمالي: ${total}`);
  if (o.message) lines.push(`كلام الزبون: ${clip(o.message, 500)}`);
  return lines.join('\n');
}

// One product the customer sent from the catalog (a product card in the chat).
export function productText(x) {
  const p = (x && x.product) || {};
  const price = money(p.salePriceAmount1000 || p.priceAmount1000, p.currencyCode);
  const lines = [`🛍️ منتج من كتالوج الواتساب: ${clip(p.title, 160) || '(من غير اسم)'}${price ? ` — ${price}` : ''}`];
  if (p.description) lines.push(clip(p.description, 300));
  if (x && x.body) lines.push(`كلام الزبون: ${clip(x.body, 500)}`);
  return lines.join('\n');
}

// A first message from a click-to-WhatsApp ad carries the ad in contextInfo.externalAdReply, and its text is only WhatsApp's
// ready line («هل يمكنني الحصول على مزيد من المعلومات حول هذا؟»). The ad goes into the words so the assistant knows what «هذا» is
// and the owner sees it in «محادثاتي» (the same way as a catalog cart).
export function adText(x) {
  const ad = x && x.contextInfo && x.contextInfo.externalAdReply;
  if (!ad || typeof ad !== 'object') return '';
  const title = clip(ad.title, 120), body = clip(ad.body, 240);
  return '\n\n📣 جاي من إعلان' + (title ? ': «' + title + '»' : '') + (body ? '\n' + body : '');
}

// Baileys' CIPHERTEXT stub: a message this linked device can't read yet (often a new contact's first message, or a chat from an
// ad). The id comes with no content; the real message follows later with the same id, once the phone resends it.
const CIPHERTEXT = 2;

// -> { payload, download, order? } or { skip: 'empty' | 'pending' | 'ignored_chat' | 'system' | 'old' }
// order = { id, token, msg }: the session asks WhatsApp for the cart's products (the token is never sent on)
// type: Baileys' upsert type ('notify' = live, 'append' = delivered after a reconnect)
export function toEvent(m, { type = 'notify', now = Math.floor(Date.now() / 1000) } = {}) {
  const key = (m && m.key) || {};
  if (!key.remoteJid || !key.id) return { skip: 'empty' };
  let jid = key.remoteJid;
  if (isLid(jid) && key.remoteJidAlt && digits(key.remoteJidAlt)) jid = key.remoteJidAlt;   // the phone number next to a hidden id
  if (ignoredJid(jid) || ignoredJid(key.remoteJid)) return { skip: 'ignored_chat' };
  const c = unwrap(m.message);
  if (!c || typeof c !== 'object') return { skip: num(m.messageStubType) === CIPHERTEXT ? 'pending' : 'empty' };
  const keys = Object.keys(c).filter(k => c[k] != null && !NOISE.has(k));
  if (!keys.length) return { skip: 'empty' };
  if (keys.some(k => SYSTEM.has(k))) return { skip: 'system' };
  const kind = keys.find(k => k === 'conversation' || TYPES[k]) || keys[0];
  const ts = num(m.messageTimestamp) || now;
  if (now - ts > (type === 'append' ? OFFLINE_MAX_AGE : LIVE_MAX_AGE)) return { skip: 'old' };

  let t = TYPES[kind] || 'unknown';
  const media = ['imageMessage', 'videoMessage', 'ptvMessage', 'audioMessage', 'documentMessage', 'stickerMessage'].includes(kind) ? c[kind] : null;
  if (kind === 'audioMessage') t = media.ptt ? 'ptt' : 'audio';
  const payload = {
    id: key.id, chat_id: toChatId(jid), from_me: !!key.fromMe, type: t, text: (String(textOf(c, kind) || '') + adText(c[kind])).trim().slice(0, 20000),
    timestamp: ts, push_name: m.pushName || '', has_media: !!media,
  };
  if (media) payload.media = { mimetype: media.mimetype || '' };
  if (media && t === 'document') payload.media.file_name = clip(media.fileName || media.title || '', 200);
  if (media && (t === 'ptt' || t === 'audio')) payload.media.seconds = num(media.seconds);
  // only a customer's picture (the assistant looks at it) or voice note (/stt hears it) is fetched; one too big is only described
  const size = media ? num(media.fileLength) : 0;
  const download = !!media && !payload.from_me && ((t === 'image' || t === 'sticker' || t === 'ptt' || t === 'audio') && size <= MAX_DOWNLOAD
    || t === 'document' && size <= MAX_DOC && !!docExt(media.fileName, media.mimetype));
  const o = kind === 'orderMessage' ? c.orderMessage : null;
  return o && o.orderId && o.token ? { payload, download, order: { id: o.orderId, token: o.token, msg: o } } : { payload, download };
}
