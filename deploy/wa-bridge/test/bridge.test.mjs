// The whole bridge on a pretend WhatsApp (fake-wa.mjs), posting to a pretend Sellybot that checks every signature.
import test from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createBridge } from '../src/server.mjs';
import { FakeWa } from '../src/fake-wa.mjs';
import { verify } from '../src/sign.mjs';
import { makeLog } from '../src/log.mjs';
import { fakeSpawn } from './fake-stt.mjs';

const SECRET = 'bridge-test-secret-0123456789abcdef0123';
const sleep = ms => new Promise(r => setTimeout(r, ms));
const quiet = makeLog('error');

// ---------- a pretend Sellybot ----------
const hooks = []; let hookStatus = [];   // statuses to answer with, in turn (then 200)
const sellybot = http.createServer((req, res) => {
  let b = ''; req.on('data', c => b += c); req.on('end', () => {
    const ok = verify(SECRET, req.headers['x-bridge-signature'], b).ok;
    const st = hookStatus.length ? hookStatus.shift() : ok ? 200 : 401;
    hooks.push({ ok, status: st, body: JSON.parse(b) });
    res.writeHead(st); res.end('{}');
  });
});
await new Promise(r => sellybot.listen(0, '127.0.0.1', r));
const hookUrl = `http://127.0.0.1:${sellybot.address().port}/api/wa-webhook.ashx?src=bridge`;

const dataDir = fs.mkdtempSync(path.join(os.tmpdir(), 'wa-bridge-test-'));
const fake = new FakeWa();
let bridge, base;
const cfgFor = port => ({ port, host: '127.0.0.1', secret: SECRET, webhookUrl: hookUrl, publicUrl: `http://127.0.0.1:${port}`, dataDir,
  maxInstances: 4, perMinute: 100, perHour: 1000, gapMin: 30, gapMax: 40, maxQueue: 50, staggerMs: 10, fake: true, fakeTyping: true,
  stt: { cli: '/opt/whisper/whisper-cli', model: '/opt/whisper/ggml-small-q5_1.bin', maxSeconds: 120, maxQueue: 4 } });
const sttSpawn = fakeSpawn({ seconds: 4, words: 'السلام عليكم عايز أعرف سعر الجاكت' });
let port = 0;
async function up() {
  if (!port) { const s = http.createServer(); await new Promise(r => s.listen(0, '127.0.0.1', r)); port = s.address().port; await new Promise(r => s.close(r)); }
  bridge = createBridge(cfgFor(port), { makeSocket: fake.factory(), log: quiet, spawn: sttSpawn });   // the port is in the config: media links carry it
  await bridge.manager.load();
  await new Promise(r => bridge.server.listen(port, '127.0.0.1', r));
  base = `http://127.0.0.1:${port}`;
}
const api = async (method, p, body, secret = SECRET) => {
  const go = () => fetch(base + p, { method, headers: { 'content-type': 'application/json', ...(secret ? { 'x-bridge-secret': secret } : {}) }, body: body ? JSON.stringify(body) : undefined });
  let r; try { r = await go(); } catch { await sleep(50); r = await go(); }   // a kept-alive connection to the bridge before its restart
  let j = null; try { j = await r.json(); } catch { }
  return { status: r.status, body: j };
};
const until = async (fn, ms = 3000) => { const t = Date.now(); for (;;) { const v = await fn(); if (v) return v; if (Date.now() - t > ms) return v; await sleep(20); } };
const hooksOf = (ev, inst) => hooks.filter(h => h.body.event === ev && (!inst || h.body.instance_id === inst));

await up();
let inst;

test('health: open says only "up"; with the secret it tells memory, numbers and the webhook', async () => {
  const open = await api('GET', '/health', null, null);
  assert.equal(open.status, 200); assert.deepEqual(open.body, { ok: true, service: 'sellybot-wa-bridge' });
  const full = await api('GET', '/health');
  assert.equal(full.body.ok, true); assert.ok(full.body.memoryMb.rss > 0); assert.equal(full.body.instances.total, 0);
});

test('the API is closed without the secret, and many wrong tries are cut off', async () => {
  assert.equal((await api('GET', '/instances', null, null)).status, 401);
  assert.equal((await api('GET', '/instances', null, 'wrong')).status, 401);
  assert.equal((await api('POST', '/instances', {}, 'wrong')).body.code, 'UNAUTHORIZED');
});

test('a new number: created by Sellybot, QR on asking, refreshed, linked by a scan', async () => {
  const c = await api('POST', '/instances', { name: 'store-7 main' });
  assert.equal(c.status, 201); inst = c.body.instance.instance_uniquename;
  assert.match(inst, /^wa[0-9a-f]{10}$/); assert.equal(c.body.instance.status, 'STOPPED');
  let q = await api('GET', `/instances/${inst}/qr-code`);
  assert.equal(q.status, 200); assert.equal(q.body.qr, null);          // starting
  q = await until(async () => { const r = await api('GET', `/instances/${inst}/qr-code`); return r.body.qr ? r : null; });
  assert.match(q.body.qr, /^data:image\/png;base64,/); assert.equal(q.body.status, 'SCAN_QR_CODE');
  fake.scan(inst, '201005556667');
  const st = await until(async () => { const r = await api('GET', `/instances/${inst}/status`); return r.body.status === 'WORKING' ? r : null; });
  assert.equal(st.body.me_id, '201005556667');
  const h = await until(() => hooksOf('session.status', inst).find(x => x.body.payload.status === 'WORKING'));
  assert.ok(h.ok, 'signed'); assert.equal(h.body.payload.me_id, '201005556667');
  const list = await api('GET', '/instances');
  assert.equal(list.body.instances[0].status, 'WORKING'); assert.equal(list.body.instances[0].me_id, '201005556667');
});

test('a customer message reaches Sellybot signed, once, with the chat id Sellybot keys on', async () => {
  hooks.length = 0;
  fake.incoming(inst, { from: '201112223334', text: 'عندكم مقاس L؟', msgId: 'M1' });
  fake.incoming(inst, { from: '201112223334', text: 'عندكم مقاس L؟', msgId: 'M1' });   // delivered twice
  const h = await until(() => hooksOf('message', inst)[0]);
  await sleep(100);
  assert.equal(hooksOf('message', inst).length, 1);
  assert.equal(h.ok, true);
  assert.deepEqual({ ...h.body.payload, timestamp: 0 }, { id: 'M1', chat_id: '201112223334@c.us', from_me: false, type: 'chat', text: 'عندكم مقاس L؟', timestamp: 0, push_name: 'Test', has_media: false });
});

// 2026-12-03: a new contact's first message from the site's wa.me link got no answer. The linked device couldn't read it at first,
// Baileys gave its id with no content, and the real message that followed with the same id was taken for a duplicate.
test('a message WhatsApp lets us read only later still reaches Sellybot, once', async () => {
  hooks.length = 0;
  fake.incoming(inst, { from: '201112223335', msgId: 'LATE1', stub: true });
  await sleep(100);
  assert.equal(hooksOf('message', inst).length, 0);   // nothing to pass on yet
  fake.incoming(inst, { from: '201112223335', text: 'أهلاً، جاي من صفحة Sellybot وعايز أعرف أكتر', msgId: 'LATE1' });
  const h = await until(() => hooksOf('message', inst)[0]);
  assert.equal(h && h.body.payload.text, 'أهلاً، جاي من صفحة Sellybot وعايز أعرف أكتر');
  fake.incoming(inst, { from: '201112223335', text: 'أهلاً، جاي من صفحة Sellybot وعايز أعرف أكتر', msgId: 'LATE1' });   // and again: a real duplicate
  await sleep(100);
  assert.equal(hooksOf('message', inst).length, 1);
});

test('groups are ignored; the owner typing on the phone is passed on as from_me', async () => {
  hooks.length = 0;
  fake.incoming(inst, { group: true, text: 'hello group' });
  fake.incoming(inst, { from: '201112223334', text: 'أيوه موجود', fromMe: true, msgId: 'O1' });
  const h = await until(() => hooksOf('message', inst)[0]);
  await sleep(80);
  assert.equal(hooksOf('message', inst).length, 1);
  assert.equal(h.body.payload.from_me, true); assert.equal(h.body.payload.id, 'O1');
});

test('a picture comes with a signed link Sellybot can fetch, and only that link works', async () => {
  hooks.length = 0;
  fake.incoming(inst, { from: '201112223334', image: true, text: 'ده عندكم؟', msgId: 'IMG1' });
  const h = await until(() => hooksOf('message', inst)[0]);
  const m = h.body.payload.media;
  assert.equal(h.body.payload.type, 'image'); assert.equal(m.mimetype, 'image/png'); assert.match(m.url, /\/media\/wa[0-9a-f]+\/IMG1\.png\?exp=\d+&sig=[0-9a-f]+$/);
  const r = await fetch(m.url); assert.equal(r.status, 200); assert.equal(r.headers.get('content-type'), 'image/png');
  assert.equal((await fetch(m.url.replace(/sig=(.)/, (_, x) => 'sig=' + (x === '0' ? '1' : '0')))).status, 403);   // always a different signature (a sig starting with 0 stayed the same)
  assert.equal((await fetch(m.url.replace('IMG1', 'IMG2'))).status, 403);
});

test("a file (a merchant's data for Sellybot) comes with its name and a link; a file goes out as a document", async () => {
  hooks.length = 0;
  const csv = Buffer.from('الكود,الاسم,السعر\n101,فستان ليلى,450\n', 'utf8');
  fake.incoming(inst, { from: '201112223334', doc: csv.toString('base64'), docName: 'prices.csv', docMime: 'text/csv', text: 'أسعاري', msgId: 'DOC1' });
  const h = await until(() => hooksOf('message', inst)[0]);
  const m = h.body.payload.media;
  assert.equal(h.body.payload.type, 'document'); assert.equal(m.file_name, 'prices.csv'); assert.equal(h.body.payload.text, 'أسعاري');
  assert.match(m.url, /\/media\/wa[0-9a-f]+\/DOC1\.csv\?exp=\d+&sig=[0-9a-f]+$/);
  const got = await fetch(m.url); assert.equal(got.status, 200); assert.equal(got.headers.get('content-type'), 'text/csv');
  assert.equal(Buffer.from(await got.arrayBuffer()).toString('utf8'), csv.toString('utf8'));
  fake.sent.length = 0;
  const r = await api('POST', `/instances/${inst}/send-document`, { chat_id: '201112223334@c.us', base64: Buffer.from('PK fake xlsx').toString('base64'),
    mimetype: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet', file_name: 'منتجات-متجري.xlsx', caption: 'املاه وابعتهولي' });
  assert.equal(r.status, 200);
  const d = await until(() => fake.sent.find(x => x.content && x.content.document));
  assert.equal(d.content.fileName, 'منتجات-متجري.xlsx'); assert.equal(d.content.caption, 'املاه وابعتهولي'); assert.match(d.content.document, /^<\d+ bytes>$/);
  assert.equal((await api('POST', `/instances/${inst}/send-document`, { chat_id: '201112223334@c.us' })).body.code, 'NO_FILE');
});

test('a voice note comes with its link and length; /stt hears it from that link or from bytes, and only with the secret', async () => {
  hooks.length = 0;
  fake.incoming(inst, { from: '201112223334', voice: true, seconds: 4, msgId: 'VN1' });
  const h = await until(() => hooksOf('message', inst)[0]);
  const m = h.body.payload.media;
  assert.equal(h.body.payload.type, 'ptt'); assert.equal(m.seconds, 4); assert.match(m.url, /\/media\/wa[0-9a-f]+\/VN1\.ogg\?exp=\d+&sig=[0-9a-f]+$/);
  const play = await fetch(m.url); assert.equal(play.status, 200); assert.equal(play.headers.get('content-type'), 'audio/ogg');   // «محادثاتي» plays it
  const r = await api('POST', '/stt', { media: m.url });
  assert.equal(r.status, 200); assert.deepEqual({ ...r.body, ms: 0 }, { text: 'السلام عليكم عايز أعرف سعر الجاكت', seconds: 4, cut: false, model: 'main', ms: 0 });
  const b = await api('POST', '/stt', { base64: Buffer.from('OggS from Messenger').toString('base64') });
  assert.equal(b.status, 200); assert.equal(b.body.text, 'السلام عليكم عايز أعرف سعر الجاكت');
  assert.equal((await api('POST', '/stt', { media: m.url.replace(/sig=./, 'sig=0') })).status, 403);
  assert.equal((await api('POST', '/stt', {})).body.code, 'NO_AUDIO');
  assert.equal((await api('POST', '/stt', { media: m.url }, null)).status, 401);
  const hl = await api('GET', '/health');
  assert.equal(hl.body.stt.on, true); assert.equal(hl.body.stt.done, 2);
});

test('sending: queued at once, "typing…" first, then sent; an idempotency key never sends twice', async () => {
  fake.sent.length = 0;
  const a = await fetch(`${base}/instances/${inst}/send-message`, { method: 'POST', headers: { 'x-bridge-secret': SECRET, 'idempotency-key': 'sb-9-0', 'content-type': 'application/json' }, body: JSON.stringify({ chat_id: '201112223334@c.us', text: 'أيوه موجود بـ 450' }) }).then(r => r.json());
  const b = await fetch(`${base}/instances/${inst}/send-message`, { method: 'POST', headers: { 'x-bridge-secret': SECRET, 'idempotency-key': 'sb-9-0', 'content-type': 'application/json' }, body: JSON.stringify({ chat_id: '201112223334@c.us', text: 'أيوه موجود بـ 450' }) }).then(r => r.json());
  assert.equal(a.status, 'pending'); assert.equal(b.message_id, a.message_id); assert.equal(b.duplicate, true);
  // WhatsApp took it: one grey tick = "sent"; then the phone's ticks: delivered, read (never backwards)
  const st = await until(async () => { const r = await api('GET', `/instances/${inst}/messages/${a.message_id}`); return r.body.data.status === 'sent' ? r : null; });
  assert.equal(st.body.data.status, 'sent'); assert.ok(st.body.data.sent_at); assert.equal(st.body.data.delivered_at, null);
  const sentKey = [...fake.sent].reverse().find(x => x.content && x.content.text).key;
  fake.ticks(inst, sentKey, 3);
  const d1 = await api('GET', `/instances/${inst}/messages/${a.message_id}`);
  assert.equal(d1.body.data.status, 'delivered'); assert.ok(d1.body.data.delivered_at); assert.equal(d1.body.data.read_at, null);
  fake.ticks(inst, sentKey, 4);
  const d2 = await api('GET', `/instances/${inst}/messages/${a.message_id}`);
  assert.equal(d2.body.data.status, 'read'); assert.ok(d2.body.data.read_at);
  fake.ticks(inst, sentKey, 3);   // a late "delivered" doesn't undo "read"
  assert.equal((await api('GET', `/instances/${inst}/messages/${a.message_id}`)).body.data.status, 'read');
  fake.ticks(inst, 'SOMEONE-ELSES', 4);   // not ours: nothing happens
  const texts = fake.sent.filter(x => x.content && x.content.text);
  assert.equal(texts.length, 1); assert.equal(texts[0].jid, '201112223334@s.whatsapp.net');
  const order = fake.sent.map(x => x.presence || 'text');
  assert.deepEqual(order.slice(0, 2), ['composing', 'text']);
  // our own message is not passed back to Sellybot as the owner typing
  hooks.length = 0; await sleep(60); assert.equal(hooksOf('message', inst).length, 0);
});

test('pacing: messages from one number go one at a time with a gap', async () => {
  fake.sent.length = 0;
  for (let i = 0; i < 3; i++) await api('POST', `/instances/${inst}/send-message`, { chat_id: '201112223334', text: 'رسالة ' + i });
  await until(() => fake.sent.filter(x => x.content && x.content.text).length === 3);
  const t = fake.sent.filter(x => x.content && x.content.text).map(x => x.at);
  assert.ok(t[1] - t[0] >= 25 && t[2] - t[1] >= 25, `gaps ${t[1] - t[0]}, ${t[2] - t[1]}`);
});

test('a number that is not on WhatsApp fails without sending; a group or nonsense is refused', async () => {
  await api('POST', '/_fake/reset'); fake.notOnWa.add('201999999999'); fake.sent.length = 0;
  const r = await api('POST', `/instances/${inst}/send-message`, { chat_id: '201999999999@c.us', text: 'عرض' });
  const st = await until(async () => { const x = await api('GET', `/instances/${inst}/messages/${r.body.message_id}`); return x.body.data.status === 'failed' ? x : null; });
  assert.equal(st.body.data.error_code, 'NOT_ON_WHATSAPP'); assert.equal(fake.sent.filter(x => x.content).length, 0);
  assert.equal((await api('POST', `/instances/${inst}/send-message`, { chat_id: '120363@g.us', text: 'x' })).body.code, 'BAD_CHAT');
  assert.equal((await api('POST', `/instances/${inst}/send-message`, { chat_id: '201112223334', text: '  ' })).body.code, 'EMPTY_TEXT');
  assert.equal((await api('POST', `/instances/nosuch1/send-message`, { chat_id: '201112223334', text: 'x' })).status, 404);
});

test('a picture by bytes, typing on demand, and a hidden number back to a phone', async () => {
  fake.sent.length = 0;
  const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64');
  const r = await api('POST', `/instances/${inst}/send-image`, { chat_id: '201112223334@c.us', base64: png.toString('base64'), mimetype: 'image/png', caption: 'العرض' });
  assert.equal(r.status, 200);
  await until(() => fake.sent.find(x => x.content && x.content.image));
  const img = fake.sent.find(x => x.content && x.content.image);
  assert.equal(img.content.caption, 'العرض'); assert.match(img.content.image, /^<\d+ bytes>$/);
  assert.equal((await api('POST', `/instances/${inst}/send-typing`, { chat_id: '201112223334' })).status, 200);
  assert.equal((await api('GET', `/instances/${inst}/lids/11112345678`)).body.phone, '201012345678');
  assert.equal((await api('GET', `/instances/${inst}/lids/99912345678@lid`)).body.phone, null);
});

test('a WebP picture («متجري» pictures) goes to WhatsApp as a JPEG', async () => {
  fake.sent.length = 0;
  const sharp = (await import('sharp')).default;
  const webp = await sharp({ create: { width: 8, height: 8, channels: 4, background: { r: 200, g: 30, b: 30, alpha: 0.5 } } }).webp().toBuffer();
  const r = await api('POST', `/instances/${inst}/send-image`, { chat_id: '201112223334@c.us', base64: webp.toString('base64'), mimetype: 'image/webp' });
  assert.equal(r.status, 200);
  const img = await until(() => fake.sent.find(x => x.content && x.content.image));
  assert.equal(img.content.mimetype, 'image/jpeg');
  const st = await until(async () => { const x = await api('GET', `/instances/${inst}/messages/${r.body.message_id}`); return x.body.data.status === 'sent' ? x : null; });
  assert.equal(st.body.data.status, 'sent');
});

test('the connection drops and comes back by itself, no QR', async () => {
  fake.drop(inst);
  const st = await until(async () => { const r = await api('GET', `/instances/${inst}/status`); return r.body.status === 'WORKING' && r.body.since ? r : null; }, 5000);
  assert.equal(st.body.status, 'WORKING');
});

test('a restart of the bridge reconnects every linked number with no new QR', async () => {
  await bridge.close();
  await up();
  const st = await until(async () => { const r = await api('GET', `/instances/${inst}/status`); return r.body.status === 'WORKING' ? r : null; });
  assert.equal(st.body.me_id, '201005556667');
});

test('the phone removes the linked device: Sellybot hears LOGGED_OUT, and a new QR is offered', async () => {
  hooks.length = 0;
  fake.phoneLogout(inst);
  const h = await until(() => hooksOf('session.status', inst).find(x => x.body.payload.status === 'LOGGED_OUT'));
  assert.ok(h && h.ok);
  assert.equal((await api('GET', `/instances/${inst}/status`)).body.status, 'LOGGED_OUT');
  assert.equal((await api('POST', `/instances/${inst}/send-message`, { chat_id: '201112223334', text: 'x' })).body.code, 'INSTANCE_NOT_READY');
  const q = await until(async () => { const r = await api('GET', `/instances/${inst}/qr-code`); return r.body.qr ? r : null; });
  assert.match(q.body.qr, /^data:image\/png/);
  fake.scan(inst, '201005556667');
  await until(async () => (await api('GET', `/instances/${inst}/status`)).body.status === 'WORKING');
});

test('logout from Sellybot drops the login; delete removes the number', async () => {
  assert.equal((await api('POST', `/instances/${inst}/logout`)).status, 200);
  const st = await api('GET', `/instances/${inst}/status`);
  assert.equal(st.body.status, 'STOPPED');
  assert.equal(fs.existsSync(path.join(dataDir, 'auth', inst, 'creds.json')), false);
  assert.equal((await api('DELETE', `/instances/${inst}`)).status, 200);
  assert.equal((await api('GET', '/instances')).body.instances.length, 0);
});

// ---------- linking with a code instead of the QR (sock.requestPairingCode) ----------
const credsOf = id => { try { return JSON.parse(fs.readFileSync(path.join(dataDir, 'auth', id, 'creds.json'), 'utf8')); } catch { return null; } };

test('linking with a code: a code for the phone number next to the QR, the phone types it, the number is linked', async () => {
  const c = await api('POST', '/instances', { name: 'pair' }); const id = c.body.instance.instance_uniquename;
  assert.equal((await api('POST', `/instances/${id}/pair`, { phone: 'abc' })).body.code, 'BAD_PHONE');
  assert.equal((await api('POST', `/instances/${id}/pair`, { phone: '12345' })).body.code, 'BAD_PHONE');
  assert.equal((await api('POST', `/instances/nosuch1/pair`, { phone: '201007770001' })).status, 404);
  const p = await api('POST', `/instances/${id}/pair`, { phone: '+20 100 777 0001' });
  assert.equal(p.status, 200); assert.match(p.body.code, /^[A-Z0-9]{8}$/); assert.ok(p.body.expires_in > 60 && p.body.expires_in <= 120, String(p.body.expires_in));
  assert.equal(p.body.status, 'SCAN_QR_CODE');
  const again = await api('POST', `/instances/${id}/pair`, { phone: '201007770001' });
  assert.equal(again.body.code, p.body.code, 'a second tap gives the same code');
  // the half-done login WhatsApp's library writes is no login: the QR is still offered, and says a code is out
  assert.equal(credsOf(id).me.name, '~');
  const q = await until(async () => { const r = await api('GET', `/instances/${id}/qr-code`); return r.body.qr ? r : null; });
  assert.equal(q.body.pairing, true); assert.equal(q.body.status, 'SCAN_QR_CODE');
  assert.equal((await api('GET', `/instances/${id}/status`)).body.status, 'SCAN_QR_CODE');
  assert.equal(fake.enterCode(id, 'WRONG123'), false);
  hooks.length = 0;
  assert.equal(fake.enterCode(id, p.body.code.slice(0, 4) + '-' + p.body.code.slice(4)), true);
  const st = await until(async () => { const r = await api('GET', `/instances/${id}/status`); return r.body.status === 'WORKING' ? r : null; });
  assert.ok(st, 'linked'); assert.equal(st.body.me_id, '201007770001');
  const h = await until(() => hooksOf('session.status', id).find(x => x.body.payload.status === 'WORKING'));
  assert.ok(h && h.ok, 'Sellybot hears WORKING, signed');
  assert.equal((await api('POST', `/instances/${id}/pair`, { phone: '201007770001' })).body.linked, true);
  assert.equal((await api('GET', `/instances/${id}/qr-code`)).body.linked, true);
  assert.equal((await api('DELETE', `/instances/${id}`)).status, 200);
});

test('a code nobody types dies with its connection: Sellybot hears nothing, the half login goes, a new code links', async () => {
  const c = await api('POST', '/instances', { name: 'pair2' }); const id = c.body.instance.instance_uniquename;
  await until(async () => (await api('GET', `/instances/${id}/qr-code`)).body.qr);   // the QR on screen first, then «اربط بكود»
  const p = await api('POST', `/instances/${id}/pair`, { phone: '201007770002' });
  assert.match(p.body.code, /^[A-Z0-9]{8}$/);
  hooks.length = 0;
  fake.qrExpire(id);
  const q = await until(async () => { const r = await api('GET', `/instances/${id}/qr-code`); return r.body.qr && r.body.pairing === false ? r : null; });
  assert.ok(q, 'a new QR, and no code out');
  assert.equal(credsOf(id), null, 'the half-done login is thrown away');
  assert.equal(fake.enterCode(id, p.body.code), false, 'the old code is dead');
  const p2 = await api('POST', `/instances/${id}/pair`, { phone: '201007770002' });
  assert.match(p2.body.code, /^[A-Z0-9]{8}$/);
  assert.equal(fake.enterCode(id, p2.body.code), true);
  assert.ok(await until(async () => (await api('GET', `/instances/${id}/status`)).body.status === 'WORKING'));
  assert.equal(hooksOf('session.status', id).filter(x => x.body.payload.status !== 'WORKING').length, 0, 'never LOGGED_OUT');
  assert.equal((await api('DELETE', `/instances/${id}`)).status, 200);
});

test('a bridge restart while a code is out: the number is not taken for linked, and the next ask starts clean', async () => {
  const c = await api('POST', '/instances', { name: 'pair3' }); const id = c.body.instance.instance_uniquename;
  const p = await api('POST', `/instances/${id}/pair`, { phone: '201007770003' });
  assert.match(p.body.code, /^[A-Z0-9]{8}$/);
  await bridge.close();
  hooks.length = 0;
  await up();
  await sleep(150);
  assert.equal((await api('GET', `/instances/${id}/status`)).body.status, 'STOPPED');
  const q = await until(async () => { const r = await api('GET', `/instances/${id}/qr-code`); return r.body.qr ? r : null; });
  assert.ok(q && q.body.pairing === false, 'a QR again');
  assert.equal(credsOf(id), null);
  assert.equal(hooksOf('session.status', id).length, 0);
  assert.equal((await api('DELETE', `/instances/${id}`)).status, 200);
});

test('webhook: a refused post is tried again; the ping says if Sellybot accepts our signature', async () => {
  const c = await api('POST', '/instances', { name: 'retry' }); const id = c.body.instance.instance_uniquename;
  await until(async () => (await api('GET', `/instances/${id}/qr-code`)).body.qr);
  fake.scan(id, '201007778889');
  await until(async () => (await api('GET', `/instances/${id}/status`)).body.status === 'WORKING');
  hooks.length = 0; hookStatus = [500];
  fake.incoming(id, { from: '201112223334', text: 'تاني', msgId: 'R1' });
  const got = await until(() => hooks.filter(h => h.body.payload && h.body.payload.id === 'R1').length >= 2 ? true : null, 6000);
  assert.ok(got, 'tried again after a 500');
  const ping = await api('POST', '/webhook-test');
  assert.equal(ping.body.ok, true); assert.equal(ping.body.status, 200);
});

test('a WhatsApp catalog cart reaches Sellybot as words, with every product WhatsApp gives for it', async () => {
  const c = await api('POST', '/instances', { name: 'cart' }); const inst = c.body.instance.instance_uniquename;
  await until(async () => (await api('GET', `/instances/${inst}/qr-code`)).body.qr);
  fake.scan(inst, '201007778890');
  await until(async () => (await api('GET', `/instances/${inst}/status`)).body.status === 'WORKING');
  hooks.length = 0;
  fake.incoming(inst, { from: '201112223334', msgId: 'CART1', order: { orderId: 'O77', itemCount: 3, orderTitle: 'تيشيرت', totalAmount1000: 700000, totalCurrencyCode: 'EGP' },
    details: { price: { total: 700000, currency: 'EGP' }, products: [{ id: 'a', name: 'تيشيرت', quantity: 2 }, { id: 'b', name: 'كاب', quantity: 1 }] } });
  const h = await until(() => hooksOf('message', inst)[0]);
  assert.equal(h.body.payload.type, 'chat');
  assert.equal(h.body.payload.text, '🛒 سلة من كتالوج الواتساب (3 منتجات):\n- تيشيرت × 2\n- كاب\nالإجمالي: 700 EGP');
  hooks.length = 0;   // WhatsApp won't say: the cart's title still goes
  fake.incoming(inst, { from: '201112223334', msgId: 'CART2', order: { orderId: 'O78', itemCount: 1, orderTitle: 'تجربة مجانية شهر' } });
  const h2 = await until(() => hooksOf('message', inst)[0]);
  assert.equal(h2.body.payload.text, '🛒 سلة من كتالوج الواتساب (1 منتج):\n- تجربة مجانية شهر');
});

test('the server refuses more numbers than it holds', async () => {
  for (let i = (await api('GET', '/instances')).body.instances.length; i < 4; i++) assert.equal((await api('POST', '/instances', {})).status, 201);
  const r = await api('POST', '/instances', {});
  assert.equal(r.status, 507); assert.equal(r.body.code, 'BRIDGE_FULL');
});

test.after(async () => { await bridge.close(); sellybot.close(); fs.rmSync(dataDir, { recursive: true, force: true }); });
