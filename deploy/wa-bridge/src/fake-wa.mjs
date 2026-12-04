// A pretend WhatsApp for tests (FAKE_WA=1, never on the server): the same socket shape the session uses, driven by hand.
//   scan(id, number)      the store's phone scans the QR
//   incoming(id, msg)     a customer (or the owner's phone, fromMe) sends something (voice: true + audio: base64 = a voice note
//                         with those bytes; without audio its bytes are a tiny PNG, like a picture)
//   phoneLogout(id)       the phone removes the linked device
//   drop(id)              the connection drops (it comes back by itself)
//   enterCode(id, code)   the store's phone types the linking code it was given (sock.requestPairingCode)
//   qrExpire(id)          WhatsApp ends a connection nobody linked (its last QR ran out): a code asked for on it dies too
// A "login" is a creds.json file in the instance's folder, so a restart reconnects with no QR, like the real one. Asking for a code
// writes a half-done login (the number, name "~", no account), as WhatsApp's library does.
import fs from 'node:fs';
import { linkedCreds, halfCreds } from './session.mjs';

const CODE_CHARS = '123456789ABCDEFGHJKLMNPQRSTVWXYZ';   // the alphabet of WhatsApp's codes (Crockford, no 0/O/I/U)

const PNG = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64');

class Ev {
  constructor() { this.h = {}; }
  on(e, f) { (this.h[e] = this.h[e] || []).push(f); }
  emit(e, x) { for (const f of this.h[e] || []) f(x); }
}

export class FakeWa {
  constructor() { this.socks = new Map(); this.sent = []; this.notOnWa = new Set(); this.qrN = 0; this.codes = new Map(); this.bytes = new Map(); this.orders = new Map(); }

  factory() {
    return async ({ id, dir }) => {
      fs.mkdirSync(dir, { recursive: true });
      const creds = () => { try { return JSON.parse(fs.readFileSync(`${dir}/creds.json`, 'utf8')); } catch { return null; } };
      const ev = new Ev(), self = this;
      let open = false, n = 0, qrShown = false, closed = false;
      const close = code => { open = false; closed = true; ev.emit('connection.update', { connection: 'close', lastDisconnect: { error: code ? { output: { statusCode: code } } : new Error('closed') } }); };
      const sock = {
        ev, dir,
        get user() { const c = creds(); return c ? { id: c.me.id } : undefined; },
        // like Baileys: only on a connection waiting to be linked; the number goes into the login at once (name "~", no account)
        async requestPairingCode(phone) {
          if (closed || open || !qrShown) throw new Error('Connection Closed');
          let code = ''; for (let i = 0; i < 8; i++) code += CODE_CHARS[Math.floor(Math.random() * CODE_CHARS.length)];
          fs.writeFileSync(`${dir}/creds.json`, JSON.stringify({ me: { id: `${phone}@s.whatsapp.net`, name: '~' }, pairingCode: code }));
          self.codes.set(id, { phone: String(phone), code, sock });
          return code;
        },
        async sendMessage(jid, content) {
          if (!open) throw new Error('not connected');
          const key = { id: `FAKE${id}${++n}`, remoteJid: jid, fromMe: true };
          self.sent.push({ instance: id, jid, key: key.id, content: content.image && Buffer.isBuffer(content.image) ? { ...content, image: `<${content.image.length} bytes>` }
            : content.document && Buffer.isBuffer(content.document) ? { ...content, document: `<${content.document.length} bytes>` } : content, at: Date.now() });
          return { key, message: content.text ? { conversation: content.text } : { imageMessage: { caption: content.caption || '' } } };
        },
        async sendPresenceUpdate(state, jid) { self.sent.push({ instance: id, jid, presence: state, at: Date.now() }); },
        async getOrderDetails(orderId, token) { const d = self.orders.get(orderId); if (!d || token !== 'TOK') throw new Error('item-not-found'); return d; },
        async onWhatsApp(jid) { const d = String(jid).split('@')[0]; return [{ jid, exists: !self.notOnWa.has(d) }]; },
        signalRepository: { lidMapping: { getPNForLID: async lid => (String(lid).startsWith('111') ? `2010${String(lid).slice(3, 11)}@s.whatsapp.net` : null) } },
        async logout() { try { fs.rmSync(`${dir}/creds.json`, { force: true }); } catch { } close(401); },
        async end() { close(0); },
        _close: close,
        _open() { open = true; ev.emit('connection.update', { connection: 'open' }); },
        _qr() { qrShown = true; ev.emit('connection.update', { qr: `FAKE-QR-${id}-${++self.qrN}` }); },
      };
      this.socks.set(id, sock);
      // a login: connect; a half-done one (a code nobody typed): WhatsApp refuses it; none: a QR
      setTimeout(() => { const c = creds(); if (linkedCreds(c)) sock._open(); else if (halfCreds(c)) close(401); else sock._qr(); }, 20);
      return { sock, authed: () => linkedCreds(creds()), download: async m => self.bytes.get(m && m.key && m.key.id) || PNG };
    };
  }

  #sock(id) { const s = this.socks.get(id); if (!s) throw new Error(`no fake socket for ${id}`); return s; }

  scan(id, number) {
    const s = this.#sock(id);
    fs.writeFileSync(`${s.dir}/creds.json`, JSON.stringify({ me: { id: `${number}:7@s.whatsapp.net` } }));
    s._close(515);   // like WhatsApp: a fresh connection right after the scan
  }

  // stub: like Baileys when this linked device can't read a message yet (a new contact, an ad's chat): the message id with no
  // content (CIPHERTEXT), the real one following later with the same id, once the phone resends it
  incoming(id, { from, text, fromMe = false, image = false, voice = false, audio, seconds = 3, type = 'notify', msgId, lid, group = false, order, details, stub = false, doc, docName, docMime }) {
    const s = this.#sock(id);
    const remoteJid = group ? '120363000000@g.us' : lid ? `${lid}@lid` : `${from}@s.whatsapp.net`;
    const message = doc ? { documentMessage: { caption: text || '', fileName: docName || 'file.txt', mimetype: docMime || 'application/octet-stream', fileLength: Buffer.from(String(doc), 'base64').length } }
      : image ? { imageMessage: { caption: text || '', mimetype: 'image/png', fileLength: 70 } }
      : order ? { orderMessage: { token: 'TOK', ...order } }
      : voice ? { audioMessage: { ptt: true, mimetype: 'audio/ogg; codecs=opus', seconds, fileLength: 70 } } : { conversation: text };
    const m = { key: { remoteJid, fromMe, id: msgId || `IN${Date.now()}${Math.random().toString(36).slice(2, 7)}` }, messageTimestamp: Math.floor(Date.now() / 1000), pushName: 'Test',
      ...(stub ? { messageStubType: 2, messageStubParameters: ['Message absent from node'] } : { message }) };
    if (order && details) this.orders.set(order.orderId, details);
    if (audio) this.bytes.set(m.key.id, Buffer.from(String(audio), 'base64'));
    if (doc) this.bytes.set(m.key.id, Buffer.from(String(doc), 'base64'));
    s.ev.emit('messages.upsert', { messages: [m], type });
    return m.key.id;
  }

  // the other phone's ticks on something we sent: 3 = reached the phone, 4 = read
  ticks(id, waId, status) { this.#sock(id).ev.emit('messages.update', [{ key: { id: waId, fromMe: true, remoteJid: 'x@s.whatsapp.net' }, update: { status } }]); }

  phoneLogout(id) { const s = this.#sock(id); fs.rmSync(`${s.dir}/creds.json`, { force: true }); s._close(401); }
  drop(id) { this.#sock(id)._close(428); }

  // the phone types the code: right = linked (a real login, then WhatsApp's fresh connection); false = wrong or dead code
  enterCode(id, code) {
    const p = this.codes.get(id), s = this.socks.get(id);
    if (!p || p.code !== String(code || '').replace(/[\s-]/g, '').toUpperCase() || !s || p.sock !== s) return false;
    this.codes.delete(id);
    fs.writeFileSync(`${s.dir}/creds.json`, JSON.stringify({ me: { id: `${p.phone}:9@s.whatsapp.net` }, account: { details: 'fake' } }));
    s._close(515);
    return true;
  }
  qrExpire(id) { this.#sock(id)._close(408); }
}
