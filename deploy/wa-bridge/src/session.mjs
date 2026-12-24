// One WhatsApp number = one "instance" = one linked-device connection.
// States (what Sellybot sees, Wapilot-style, in brackets):
//   idle (STOPPED)          no connection: never linked, a QR nobody looked at, or logged out on purpose
//   connecting (STARTING)   opening the connection
//   qr (SCAN_QR_CODE)       waiting for the store's phone to scan the QR
//   open (WORKING)          linked and connected
//   disconnected (DISCONNECTED) linked, the connection dropped, trying again with a growing wait
//   logged_out (LOGGED_OUT) the phone removed the linked device (or WhatsApp did): a new QR is needed
//   failed (FAILED)         WhatsApp refused the number (403)
import fs from 'node:fs';
import crypto from 'node:crypto';
import { Seen } from './dedupe.mjs';
import { Pacer, typingMs } from './pace.mjs';
import { toEvent, cartText, MAX_DOWNLOAD, MAX_DOC, docExt } from './parse.mjs';
import { toJid, digits, isLid } from './jid.mjs';
import { mediaUrl } from './sign.mjs';
import { photoForWhatsApp } from './media.mjs';

export const STATUS = { idle: 'STOPPED', connecting: 'STARTING', qr: 'SCAN_QR_CODE', open: 'WORKING', disconnected: 'DISCONNECTED', logged_out: 'LOGGED_OUT', failed: 'FAILED' };
const QR_IDLE_MS = 120000;      // a QR on nobody's screen for this long: the connection is closed (it's opened again when asked)
const QR_WATCHED_MS = 45000;    // a QR asked for this recently is renewed when WhatsApp lets it expire
const CATCH_UP_MS = 120000;     // what waited while a number was away should have come by then
const DOWN_NOTICE_MS = 90000;   // a dropped connection is reported only if it isn't back by then
// Linking with a code instead of the QR (the store's phone can't scan a QR shown on its own screen): WhatsApp's library asks for an
// 8-character code for a phone number on a connection that is waiting to be linked (sock.requestPairingCode); the owner types it in
// WhatsApp ← الأجهزة المرتبطة ← «الربط برقم التليفون بدلًا من ذلك». The code lives only as long as that connection, which WhatsApp
// ends after its last QR (about 2½ minutes from its start), so a code is asked for on a fresh connection.
export const PAIR_MS = 120000;  // what we tell Sellybot a code is good for (under the connection's life)
const PAIR_FRESH_MS = 15000;    // a connection older than this gets a new one before a code is asked on it
const PAIR_WAIT_MS = 20000;     // how long to wait for the connection to be ready for a code

// A real login (creds.json): WhatsApp's library writes the number into it as soon as a code is asked for, with the name "~" and no
// account yet; the account comes when the phone accepts. Such a half-done login is not linked (and is thrown away unless it finishes).
export function linkedCreds(c) { return !!(c && c.me && c.me.id) && !(c.me.name === '~' && !c.account); }
export function halfCreds(c) { return !!(c && c.me && c.me.id) && !linkedCreds(c); }

export class BridgeError extends Error {
  constructor(status, code, message) { super(message || code); this.status = status; this.code = code; }
}

const RANK = { pending: 0, sent: 1, delivered: 2, read: 3 };   // how far a sent message got
export class Session {
  constructor({ id, name, createdAt, cfg, log, makeSocket, media, emit, qrToDataUrl, now = Date.now }) {
    Object.assign(this, { id, name: name || id, createdAt: createdAt || new Date(now()).toISOString(), cfg, log, makeSocket, media, emit, qrToDataUrl, now });
    this.dir = `${cfg.dataDir}/auth/${id}`;
    this.state = 'idle'; this.reason = null; this.since = now(); this.number = null; this.qr = null; this.qrAt = 0; this.lastQrAsk = 0;
    this.sock = null; this.starting = null; this.attempts = 0; this.retryTimer = null; this.downTimer = null; this.stopping = false;
    this.pairCode = null; this.pairPhone = null; this.pairAt = 0; this.qrStart = 0;   // a linking code asked for, and when this connection's first QR came
    this.seen = new Seen(4000, 12 * 3600e3, now);        // message ids already passed on to Sellybot
    this.sentIds = new Seen(3000, 6 * 3600e3, now);      // what we sent (never passed back as the owner typing)
    this.idem = new Seen(5000, 24 * 3600e3, now);        // Sellybot's idempotency keys -> our message id
    this.statuses = new Seen(8000, 24 * 3600e3, now);    // our message id -> { status, error, sent_at, delivered_at, read_at }
    this.byWa = new Seen(8000, 24 * 3600e3, now);        // WhatsApp's id of what we sent -> our message id (its ticks come back by that id)
    this.recent = new Seen(500, 3600e3, now);            // what we sent, for WhatsApp's retry requests (getMessage)
    this.onWa = new Seen(5000, 24 * 3600e3, now);        // "is this number on WhatsApp?" answers
    this.talked = new Seen(20000, 7 * 24 * 3600e3, now); // customers who wrote to this number (surely on WhatsApp)
    this.pacer = new Pacer({ gapMin: cfg.gapMin, gapMax: cfg.gapMax, perMinute: cfg.perMinute, perHour: cfg.perHour, maxQueue: cfg.maxQueue, now });
  }

  get status() { return STATUS[this.state]; }
  #creds() { try { return JSON.parse(fs.readFileSync(`${this.dir}/creds.json`, 'utf8')); } catch { return null; } }
  authed() { return linkedCreds(this.#creds()); }
  info() {
    return { instance_uniquename: this.id, instance_name: this.name, status: this.status, state: this.state, me_id: this.number || '',
      is_api: true, since: new Date(this.since).toISOString(), reason: this.reason || '', created_at: this.createdAt, queue: this.pacer.pending };
  }

  #set(state, reason = null) {
    if (this.state === state && this.reason === reason) return;
    const was = this.state;
    this.state = state; this.reason = reason; this.since = this.now();
    this.log.info('state', { instance: this.id, from: was, to: state, reason });
    // what Sellybot acts on: linked, unlinked from the phone, refused. A stop (a bridge restart, Sellybot's own logout) isn't news;
    // a dropped connection is told only when it stays down (#retry)
    if (state === 'open' || state === 'logged_out' || state === 'failed') this.#announce();
  }
  #announce() {
    this.emit({ event: 'session.status', instance_id: this.id, payload: { status: this.status, state: this.state, me_id: this.number || '', reason: this.reason || '' } });
  }

  // ---------- the connection ----------
  start() {
    if (this.sock) return Promise.resolve();
    if (this.starting) return this.starting;
    clearTimeout(this.retryTimer); this.retryTimer = null; this.stopping = false;
    // a code that was asked for and never accepted left a half-done login: it would only be refused, so the connection starts clean
    // (not while a code is out: the phone accepting it restarts the connection, and that one must keep the new login)
    if (!this.pairCode && halfCreds(this.#creds())) try { fs.rmSync(this.dir, { recursive: true, force: true }); } catch { }
    this.qrStart = 0;
    if (this.state !== 'disconnected') this.#set('connecting');
    this.starting = (async () => {
      try {
        const { sock, authed, download } = await this.makeSocket({ id: this.id, dir: this.dir, log: this.log, getMessage: key => this.recent.get(key && key.id) });
        this.sock = sock; this.download = download; this.authedNow = authed;
        this.#traceWaiting(sock);
        sock.ev.on('connection.update', u => this.#onConnection(sock, u));
        sock.ev.on('messages.upsert', u => this.#onUpsert(u).catch(e => this.log.warn('upsert failed', { instance: this.id, error: e.message })));
        sock.ev.on('messages.update', u => { try { this.#onTicks(u); } catch (e) { this.log.warn('ticks failed', { instance: this.id, error: e.message }); } });
      } catch (e) {
        this.log.warn('connect failed', { instance: this.id, error: e.message });
        this.sock = null;
        this.#retry('connect_failed');
      } finally { this.starting = null; }
    })();
    return this.starting;
  }

  // what waited at WhatsApp while this number was away, and whether it all came: a number whose "waiting" line has no "caught up"
  // after it is linked but deaf (2026-12-16: hours with no messages while it showed as connected). Counts only.
  #traceWaiting(sock) {
    const ws = sock && sock.ws;
    if (!ws || typeof ws.on !== 'function') return;
    const child = (n, tag) => (Array.isArray(n && n.content) && n.content.find(c => c && c.tag === tag) || {}).attrs || {};
    let timer = null;
    const done = () => { clearTimeout(timer); timer = null; };
    ws.on('CB:ib,,offline_preview', n => {
      const a = child(n, 'offline_preview');
      this.log.info('waiting', { instance: this.id, count: +a.count || 0, message: +a.message || 0, status: +a.status || 0, receipt: +a.receipt || 0, notification: +a.notification || 0 });
      done();
      timer = setTimeout(() => this.log.warn('still not caught up, this number may be deaf', { instance: this.id }), CATCH_UP_MS); timer.unref?.();
    });
    ws.on('CB:ib,,offline', n => { done(); this.log.info('caught up', { instance: this.id, count: +child(n, 'offline').count || 0 }); });
    ws.on('close', done);
  }

  #onConnection(sock, u) {
    if (sock !== this.sock) return;   // an old connection's last words
    if (u.qr) {
      this.qrAt = this.now();
      if (!this.qrStart) this.qrStart = this.qrAt;
      this.#set('qr');
      Promise.resolve(this.qrToDataUrl(u.qr)).then(d => { if (sock === this.sock) this.qr = d; }).catch(() => { });
    }
    if (u.connection === 'open') {
      clearTimeout(this.downTimer); this.downTimer = null;
      this.attempts = 0; this.qr = null; this.pairCode = null;
      this.number = digits((sock.user && sock.user.id) || '') || this.number;
      this.#set('open');
    }
    if (u.connection === 'close') {
      const err = u.lastDisconnect && u.lastDisconnect.error;
      const code = err && err.output ? err.output.statusCode : err && err.statusCode;
      this.sock = null; this.qr = null;
      if (code !== 515) this.pairCode = null;   // the code dies with its connection (515: the phone accepted it, a new connection logs in)
      this.#closed(code);
    }
  }

  #closed(code) {
    const wasLinked = this.state === 'open' || this.state === 'disconnected' || !!this.number;
    if (this.stopping) { this.stopping = false; this.#set('idle', this.reasonOnStop || null); this.reasonOnStop = null; return; }
    if (code === 401 || code === 411) {           // the phone (or WhatsApp) removed this linked device
      this.#wipe(); this.number = null;
      this.#set(wasLinked ? 'logged_out' : 'idle', wasLinked ? 'logged_out' : 'qr_refused');
      return;
    }
    if (code === 403) { this.#set('failed', 'forbidden'); return; }
    if (code === 515) { this.start(); return; }    // WhatsApp asks for a fresh connection right after the scan
    if (!this.authedNow || !this.authedNow()) {
      // the QR expired: renewed only while someone is looking at it
      if (this.now() - this.lastQrAsk < QR_WATCHED_MS) { setTimeout(() => this.start(), 500).unref?.(); this.#set('connecting'); }
      else this.#set('idle', 'qr_expired');
      return;
    }
    this.#retry(code === 440 ? 'replaced' : 'connection_lost', code === 440);
  }

  #retry(reason, slow = false) {
    if (this.state === 'open') { this.#set('disconnected', reason); }
    else if (this.state !== 'disconnected' && this.authed()) this.#set('disconnected', reason);
    else if (!this.authed()) { this.#set('idle', reason); return; }
    const n = this.attempts++;
    const wait = Math.min(slow ? 300000 : 60000, 1000 * 2 ** n) + Math.floor(Math.random() * 1000);
    clearTimeout(this.retryTimer);
    this.retryTimer = setTimeout(() => { this.retryTimer = null; this.start(); }, wait);
    this.retryTimer.unref?.();
    if (!this.downTimer) {
      this.downTimer = setTimeout(() => { this.downTimer = null; if (this.state !== 'open') this.#announce(); }, DOWN_NOTICE_MS);
      this.downTimer.unref?.();
    }
  }

  #wipe() {
    try { fs.rmSync(this.dir, { recursive: true, force: true }); } catch { }
    // a key write may land after the close: once more a moment later
    setTimeout(() => { if (!this.sock) try { fs.rmSync(this.dir, { recursive: true, force: true }); } catch { } }, 2000).unref?.();
  }

  // close the connection, keep the link (a restart of the bridge, or a QR nobody looks at)
  async stop(reason = null) {
    clearTimeout(this.retryTimer); this.retryTimer = null; clearTimeout(this.downTimer); this.downTimer = null;
    if (this.starting) await this.starting;
    const sock = this.sock;
    if (!sock) { if (this.state !== 'logged_out' && this.state !== 'failed') this.#set('idle', reason); return; }
    this.stopping = true; this.reasonOnStop = reason;
    try { await sock.end(undefined); } catch { }
    if (this.sock === sock) { this.sock = null; this.stopping = false; this.#set('idle', reason); }
  }

  // unlink the phone: WhatsApp drops the linked device, the saved login is deleted, a new QR is needed
  async logout() {
    clearTimeout(this.retryTimer); this.retryTimer = null; clearTimeout(this.downTimer); this.downTimer = null;
    if (this.starting) await this.starting;
    const sock = this.sock;
    this.stopping = true; this.reasonOnStop = 'logout';
    if (sock) {
      try { if (this.state === 'open') await sock.logout(); else await sock.end(undefined); } catch { }
    }
    this.sock = null; this.stopping = false; this.number = null; this.qr = null;
    this.#wipe();
    this.#set('idle', 'logout');
  }

  // a QR nobody has asked for in a while: close it (opened again on the next ask)
  sweepIdle() {
    if (this.pairCode && this.now() - this.pairAt < PAIR_MS + 30000) return;   // someone is typing the code in WhatsApp
    if ((this.state === 'qr' || this.state === 'connecting') && this.sock && !this.authed() && this.now() - this.lastQrAsk > QR_IDLE_MS) this.stop('qr_idle');
  }

  // the QR for the dashboard: { qr, status }; asking for it starts the connection when there's none.
  // pairing: true while a linking code asked for on this connection can still be typed in WhatsApp
  askQr() {
    this.lastQrAsk = this.now();
    if (this.state === 'open') return { qr: null, status: this.status, linked: true };
    if (this.state === 'failed') return { qr: null, status: this.status };
    if (!this.sock && !this.starting && this.state !== 'disconnected') this.start();
    return { qr: this.state === 'qr' ? this.qr : null, status: this.status, pairing: !!this.pairCode };
  }

  // a linking code for this phone number (digits with the country code): { code, status, expires_in }, or { linked: true } when it is
  // linked already. The QR keeps working next to it; whichever the phone uses links the number.
  async pair(phone) {
    const d = digits(phone);
    if (!d || d.length < 8 || d.length > 15) throw new BridgeError(400, 'BAD_PHONE', 'phone: the number with its country code, digits only');
    if (this.state === 'open') return { linked: true, status: this.status, me_id: this.number || '' };
    if (this.state === 'failed') throw new BridgeError(409, 'INSTANCE_FAILED', 'WhatsApp refused this number');
    if (this.authed()) throw new BridgeError(409, 'ALREADY_LINKED', 'this number has a login: log it out first');
    this.lastQrAsk = this.now();
    // the same number again a moment later (a second tap): the same code, on the same connection
    if (this.pairCode && this.pairPhone === d && this.sock && this.now() - this.pairAt < PAIR_MS - 30000) return this.#pairInfo();
    // a fresh connection: a code on an old one would die with it in a moment (and one connection carries one code)
    if (this.starting) await this.starting;
    if (this.sock && (this.pairCode || this.state !== 'qr' || this.now() - this.qrStart > PAIR_FRESH_MS)) await this.stop('pair');
    this.pairCode = null;
    if (!this.sock) await this.start();
    const t0 = Date.now();
    while (!(this.state === 'qr' && this.sock) && Date.now() - t0 < PAIR_WAIT_MS) await new Promise(r => setTimeout(r, 100));
    const sock = this.sock;
    if (!(this.state === 'qr' && sock) || typeof sock.requestPairingCode !== 'function') throw new BridgeError(504, 'PAIR_NOT_READY', 'WhatsApp is not ready for a code yet, try again');
    this.#tracePairing(sock);
    let code;
    try { code = await sock.requestPairingCode(d); }
    catch (e) { this.log.warn('pairing code failed', { instance: this.id, error: e.message }); throw new BridgeError(502, 'PAIR_FAILED', 'WhatsApp gave no code'); }
    code = String(code || '').toUpperCase();
    if (sock !== this.sock || !/^[A-Z0-9]{8}$/.test(code)) throw new BridgeError(502, 'PAIR_FAILED', 'WhatsApp gave no code');
    this.pairCode = code; this.pairPhone = d; this.pairAt = this.now();
    this.log.info('pairing code', { instance: this.id });
    return this.#pairInfo();
  }
  // what WhatsApp answers while a code is out (2026-12-07: a code was refused by the phone with no error on our side): the shape of
  // the link frames only (tags, stage, type, error code), never their keys or anyone's number. Stops with the connection or after the code's life.
  #tracePairing(sock) {
    const ws = sock && sock.ws;
    if (!ws || typeof ws.on !== 'function' || sock.pairTraced) return;
    sock.pairTraced = true;
    const kids = n => Array.isArray(n && n.content) ? n.content.map(k => k && k.tag).filter(Boolean) : [];
    const pick = n => { const o = {}; for (const k of ['type', 'stage', 'code', 'text', 'reason', 'xmlns']) if (n.attrs && n.attrs[k] != null) o[k] = String(n.attrs[k]).slice(0, 60); return o; };
    const onFrame = f => {
      if (!f || typeof f !== 'object' || !f.tag) return;
      const k = kids(f);
      const linky = k.some(t => /link_code|pair|error|device/.test(t)) || (f.attrs && f.attrs.type === 'link_code_companion_reg');
      if (!(linky || ['stream:error', 'failure', 'success', 'ib'].includes(f.tag))) return;
      const sub = Array.isArray(f.content) ? f.content.filter(x => x && x.tag).map(x => ({ tag: x.tag, ...pick(x), kids: kids(x) })) : [];
      this.log.info('pairing frame', { instance: this.id, tag: f.tag, ...pick(f), sub });
    };
    ws.on('frame', onFrame);
    const t = setTimeout(() => { try { ws.off('frame', onFrame); } catch { } }, PAIR_MS + 60000); t.unref?.();
  }
  #pairInfo() { return { code: this.pairCode, status: this.status, expires_in: Math.max(0, Math.round((PAIR_MS - (this.now() - this.pairAt)) / 1000)) }; }

  // ---------- incoming ----------
  async #onUpsert({ messages, type }) {
    for (const m of messages || []) {
      const key = m && m.key;
      if (!key || !key.id) continue;
      if (key.fromMe && this.sentIds.has(key.id)) continue;      // our own message coming back
      const r = toEvent(m, { type, now: Math.floor(this.now() / 1000) });
      if (r.skip) {
        if (r.skip === 'pending') this.log.info('a message not readable yet, waiting for the phone to resend it', { instance: this.id });
        if (r.skip === 'old') this.log.info('a message came too late to answer', { instance: this.id, from_me: !!key.fromMe, minutes: Math.round((this.now() / 1000 - Number(m.messageTimestamp || 0)) / 60) });
        continue;
      }
      // the same message twice. Checked after toEvent (2026-12-03): a 'pending' one comes again with its content and the same id,
      // and marking it seen then dropped a new contact's first message from the site's WhatsApp link (no answer at all)
      if (!this.seen.add(key.id)) continue;
      const p = r.payload;
      if (!p.from_me) { const d = digits(p.chat_id); if (d) this.talked.add(d); }
      if (r.download && this.download) {
        try {
          const buf = await this.download(m);
          const doc = p.type === 'document';
          if (buf && buf.length && buf.length <= (doc ? MAX_DOC : MAX_DOWNLOAD)) {
            const file = this.media.save(this.id, key.id, buf, p.media.mimetype, doc ? docExt(p.media.file_name, p.media.mimetype) : '');
            p.media.url = mediaUrl(this.cfg.publicUrl, this.cfg.secret, this.id, file);
          }
        } catch (e) { this.log.warn('media download failed', { instance: this.id, error: e.message }); }
      }
      if (r.order && this.sock && typeof this.sock.getOrderDetails === 'function') {
        try {   // the cart's product names; WhatsApp only puts the first one's in the message itself
          const d = await Promise.race([this.sock.getOrderDetails(r.order.id, r.order.token), new Promise((_, no) => setTimeout(() => no(new Error('timeout')), 8000))]);
          if (d && d.products && d.products.length) p.text = cartText(r.order.msg, d).slice(0, 4000);
        } catch (e) { this.log.warn('cart details failed', { instance: this.id, error: e.message }); }
      }
      this.emit({ event: 'message', instance_id: this.id, payload: p });
    }
  }

  // ---------- outgoing ----------
  #ready() { if (this.state !== 'open' || !this.sock) throw new BridgeError(409, 'INSTANCE_NOT_READY', 'this number is not connected'); }

  async #onWhatsApp(jid) {
    if (isLid(jid)) return true;
    const d = digits(jid);
    if (!d || this.talked.has(d)) return true;
    const hit = this.onWa.get(d);
    if (hit !== undefined) return hit;
    try {
      const r = await this.sock.onWhatsApp(jid);
      const yes = Array.isArray(r) ? r.some(x => x && x.exists) : true;
      this.onWa.set(d, yes);
      return yes;
    } catch { return true; }   // can't tell: try sending
  }

  // queued now, sent in its turn; { message_id, status: 'pending' } right away
  #queue(chatId, idem, content, textForTyping) {
    this.#ready();
    const jid = toJid(chatId);
    if (!jid) throw new BridgeError(400, 'BAD_CHAT', 'chat_id is not a person on WhatsApp');
    if (idem) { const was = this.idem.get(idem); if (was) return { message_id: was, status: (this.statuses.get(was) || {}).status || 'pending', duplicate: true }; }
    const mid = 'sb' + crypto.randomBytes(9).toString('hex');
    if (idem) this.idem.set(idem, mid);
    this.statuses.set(mid, { status: 'pending' });
    this.pacer.push(async () => {
      const sock = this.sock;
      if (this.state !== 'open' || !sock) { this.statuses.set(mid, { status: 'failed', error: 'INSTANCE_NOT_READY' }); return; }
      if (!(await this.#onWhatsApp(jid))) { this.statuses.set(mid, { status: 'failed', error: 'NOT_ON_WHATSAPP' }); return; }
      if (textForTyping != null) {
        try { await sock.sendPresenceUpdate('composing', jid); } catch { }
        await new Promise(r => setTimeout(r, this.cfg.fakeTyping ? 5 : typingMs(textForTyping)));
      }
      const sent = await sock.sendMessage(jid, typeof content === 'function' ? await content() : content);
      if (textForTyping != null) sock.sendPresenceUpdate('paused', jid).catch(() => { });
      const waId = sent && sent.key && sent.key.id;
      if (waId) { this.sentIds.add(waId); this.recent.set(waId, sent.message); }
      // WhatsApp's server took it (one grey tick): "sent". "delivered" (two ticks) and "read" (blue) come later in messages.update.
      this.statuses.set(mid, { status: 'sent', wa_id: waId || '', sent_at: new Date(this.now()).toISOString() });
      if (waId) this.byWa.set(waId, mid);
    }).catch(e => {
      this.statuses.set(mid, { status: 'failed', error: e.code || 'SEND_FAILED' });
      this.log.warn('send failed', { instance: this.id, error: e.message });
    });
    return { message_id: mid, status: 'pending' };
  }

  sendText(chatId, text, idem) {
    const t = String(text || '');
    if (!t.trim()) throw new BridgeError(400, 'EMPTY_TEXT', 'text is empty');
    if (t.length > 20000) throw new BridgeError(413, 'TOO_LONG', 'text is too long');
    return this.#queue(chatId, idem, { text: t }, t);
  }

  // image: a Buffer, or a https URL WhatsApp's library downloads itself
  sendImage(chatId, { buffer, url, mimetype, caption }, idem) {
    if (!buffer && !url) throw new BridgeError(400, 'NO_IMAGE', 'send url or base64');
    if (buffer && buffer.length > 10 * 1024 * 1024) throw new BridgeError(413, 'TOO_LARGE', 'the picture is over 10 MB');
    // built when its turn comes: a WebP becomes a JPEG first (media.mjs photoForWhatsApp)
    const content = async () => {
      let b = buffer, mt = mimetype;
      if (b) { const j = await photoForWhatsApp(b, mt); if (j.error) this.log.warn('picture not converted', { instance: this.id, error: j.error }); b = j.buffer; mt = j.mimetype; }
      this.log.info('picture out', { instance: this.id, bytes: b ? b.length : 0, type: mt || '' });
      return { image: b || { url }, ...(caption ? { caption: String(caption).slice(0, 1024) } : {}), ...(mt ? { mimetype: mt } : {}) };
    };
    return this.#queue(chatId, idem, content, null);
  }

  // a file (Sellybot's ready Excel for a merchant's products): a Buffer, its type and the name the phone shows
  sendDocument(chatId, { buffer, mimetype, fileName, caption }, idem) {
    if (!buffer || !buffer.length) throw new BridgeError(400, 'NO_FILE', 'send base64');
    if (buffer.length > 10 * 1024 * 1024) throw new BridgeError(413, 'TOO_LARGE', 'the file is over 10 MB');
    const content = { document: buffer, mimetype: String(mimetype || 'application/octet-stream'), fileName: String(fileName || 'file').slice(0, 120), ...(caption ? { caption: String(caption).slice(0, 1024) } : {}) };
    return this.#queue(chatId, idem, content, null);
  }

  async typing(chatId, state = 'composing') {
    this.#ready();
    const jid = toJid(chatId);
    if (!jid) throw new BridgeError(400, 'BAD_CHAT', 'chat_id is not a person on WhatsApp');
    await this.sock.sendPresenceUpdate(state === 'paused' ? 'paused' : 'composing', jid);
  }

  messageStatus(mid) { return this.statuses.get(mid) || null; }

  // the ticks of what we sent: WAMessageStatus 3 = DELIVERY_ACK (reached the phone), 4 = READ, 5 = PLAYED. A status only moves forward.
  #onTicks(updates) {
    for (const u of updates || []) {
      const key = u && u.key, st = u && u.update && u.update.status;
      if (!key || !key.fromMe || st == null) continue;
      const mid = this.byWa.get(key.id); if (!mid) continue;
      const cur = this.statuses.get(mid); if (!cur || cur.status === 'failed') continue;
      const n = typeof st === 'number' ? st : ({ DELIVERY_ACK: 3, READ: 4, PLAYED: 5 })[String(st)] || 0;
      const to = n >= 4 ? 'read' : n === 3 ? 'delivered' : null;
      if (!to || RANK[to] <= (RANK[cur.status] || 0)) continue;
      const at = new Date(this.now()).toISOString(), next = { ...cur, status: to };
      if (!next.delivered_at) next.delivered_at = at;
      if (to === 'read') next.read_at = at;
      this.statuses.set(mid, next);
    }
  }

  async lidPhone(lid) {
    this.#ready();
    const map = this.sock.signalRepository && this.sock.signalRepository.lidMapping;
    if (!map || !map.getPNForLID) return null;
    try { return digits(await map.getPNForLID(String(lid).includes('@') ? lid : `${lid}@lid`)); } catch { return null; }
  }
}
