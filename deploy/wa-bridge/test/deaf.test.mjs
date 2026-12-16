// A number must not go deaf: contacts' statuses are acked, and what waited at WhatsApp is asked for until the end marker.
// The real library runs against a local websocket; only its handshake encryption is skipped by feeding frames to the socket's own events.
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { once } from 'node:events';
import { createRequire } from 'node:module';
import makeWASocket, { useMultiFileAuthState, decodeBinaryNode } from '@whiskeysockets/baileys';
import pino from 'pino';
const { WebSocketServer } = createRequire(createRequire(import.meta.url).resolve('@whiskeysockets/baileys'))('ws');

test.after(() => setImmediate(() => process.exit()));   // the library keeps a one-minute timer alive
const wait = ms => new Promise(r => setTimeout(r, ms));
async function setup() {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'deaf-'));
  const srv = new WebSocketServer({ port: 0, host: '127.0.0.1' }), raw = [];
  srv.on('connection', c => c.on('message', d => raw.push(Buffer.from(d))));   // what goes to WhatsApp (not encrypted before the handshake ends)
  await once(srv, 'listening');
  const { state } = await useMultiFileAuthState(dir);
  state.creds.me = { id: '201000000000:5@s.whatsapp.net', lid: '99:5@lid', name: 'T' };
  const sock = makeWASocket({ auth: state, logger: pino({ level: 'silent' }), waWebSocketUrl: `ws://127.0.0.1:${srv.address().port}/`, markOnlineOnConnect: false });
  sock.ev.on('connection.update', () => { });
  await once(sock.ws, 'open');
  await wait(100);
  // the login waits for WhatsApp's answer on the same event: it must not take our frames for it
  for (const l of sock.ws.listeners('frame')) if (!String(l).includes('sbCatchUp')) sock.ws.off('frame', l);
  const sent = async () => {
    const out = [];
    for (const b of raw) for (const intro of [0, 4]) {
      const len = (b[intro] << 16) | (b[intro + 1] << 8) | b[intro + 2];
      if (len === b.length - intro - 3) { try { out.push(await decodeBinaryNode(b.subarray(intro + 3))); } catch { } break; }
    }
    return out;
  };
  // as the library's own receiver does: the raw frame first, then its tag
  const get = n => { sock.ws.emit('frame', n); sock.ws.emit(`CB:${n.tag}${n.tag === 'ib' ? ',,' + n.content[0].tag : ''}`, n); };
  const asks = async () => (await sent()).filter(n => n.tag === 'ib' && n.content?.[0]?.tag === 'offline_batch').length;
  return { sock, sent, get, asks, end: async () => { for (const c of srv.clients) c.terminate(); srv.close(); await Promise.race([sock.end(undefined), wait(500)]); await wait(50); fs.rmSync(dir, { recursive: true, force: true }); } };
}
const status = (id, offline) => ({ tag: 'status', attrs: { from: 'status@broadcast', participant: '1000@lid', type: 'media', id, t: '1797370000', ...(offline ? { offline: '1' } : {}) }, content: [{ tag: 'enc', attrs: { type: 'skmsg', v: '2' }, content: Buffer.from('x') }] });
const ib = (tag, count) => ({ tag: 'ib', attrs: { from: 's.whatsapp.net' }, content: [{ tag, attrs: { count: String(count) } }] });

test('a status is acked, live and after a reconnect, without an error code', async () => {
  const s = await setup();
  s.get(status('LIVE1')); s.get(status('OFF1', true)); await wait(80);
  const acks = (await s.sent()).filter(n => n.tag === 'ack');
  assert.deepEqual(acks.map(a => ({ ...a.attrs })), ['LIVE1', 'OFF1'].map(id => ({ id, to: 'status@broadcast', class: 'status', participant: '1000@lid', type: 'media' })));
  await s.end();
});

test('over 100 waiting: the next batch is asked for until the end marker, then no more', async () => {
  const s = await setup();
  s.get(ib('offline_preview', 250)); await wait(60);
  assert.equal(await s.asks(), 1);
  for (let i = 0; i < 100; i++) s.get(status('a' + i, true));
  await wait(60); assert.equal(await s.asks(), 1, 'not before the batch goes quiet');
  await wait(120); assert.equal(await s.asks(), 2);
  for (let i = 0; i < 100; i++) s.get(status('b' + i, true));
  await wait(200); assert.equal(await s.asks(), 3);
  for (let i = 0; i < 50; i++) s.get(status('c' + i, true));
  s.get(ib('offline', 250));
  await wait(200); assert.equal(await s.asks(), 3);
  s.get(status('late', true)); await wait(200); assert.equal(await s.asks(), 3);
  assert.equal((await s.sent()).filter(n => n.tag === 'ack').length, 251);
  await s.end();
});

test('live messages ask for nothing', async () => {
  const s = await setup();
  s.get(status('L')); await wait(200);
  assert.equal(await s.asks(), 0);
  await s.end();
});
