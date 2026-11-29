// Customers' voice notes -> words, on this server (whisper.cpp's whisper-cli; the user's choice 2026-11-29: no outside
// company, the voice never leaves our machines). Sellybot calls POST /stt (server.mjs) and gives the words to its assistant.
// - One at a time: Whisper takes every core it is given. A short queue; more than that is "busy" and Sellybot asks the
//   customer to type, like before.
// - The bridge comes first: ffmpeg and Whisper run at the lowest CPU priority, so WhatsApp messages keep flowing.
// - Only the first maxSeconds of a long voice note are heard (cut: true says so).
// - Speed on the 1 GB VM (2026-11-29, nice 19, 2 threads): Whisper always encodes 30 seconds unless told the real length
//   (-ac, 50 frames a second): with it, small = ~4 s of work per second of voice, base = ~1 s. So a short voice note gets the
//   better model (small), a long one, or any while others wait, the fast one (fastModel, base): SETUP.md §13.
// - Off until STT_CLI and STT_MODEL are set (SETUP.md «Voice notes»): /stt answers 503 STT_OFF and nothing else changes.
import { spawn as nodeSpawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { BridgeError } from './session.mjs';

// What Whisper "hears" in silence or music: lines it learnt from subtitles, never something a customer said
const JUNK = [/نانسي\s*قنقر/, /اشتركوا?\s+في\s+(ال)?قناة/, /(شكرا|شكراً)\s+(لكم\s+)?(على|علي|ل)\s*(ال)?مشاهدة/, /^\s*\[.*\]\s*$/, /^\s*\(.*\)\s*$/,
  /^\s*(موسيقى|موسيقي|music|♪+)\s*$/i, /subtitles?\s+by/i, /amara\.org/i];

export function clean(raw) {
  const lines = String(raw || '').split(/\r?\n/).map(l => l.replace(/\[[^\]]*\]|\([^)]*موسيق[^)]*\)|♪/g, ' ').replace(/\s+/g, ' ').trim()).filter(Boolean);
  const kept = lines.filter(l => !JUNK.some(rx => rx.test(l)));
  return kept.join(' ').replace(/\s+/g, ' ').trim().slice(0, 2000);
}

export class Stt {
  constructor({ cli, model, fastModel = '', fastAfter = 12, vadModel = '', ffmpeg = 'ffmpeg', threads = 2, beam = 1, maxSeconds = 120, maxQueue = 4,
    timeoutMs = 180000, lang = 'ar', trim = true, tmpDir = os.tmpdir(), log, spawn = nodeSpawn } = {}) {
    Object.assign(this, { cli, model, fastModel, fastAfter, vadModel, ffmpeg, threads, beam, maxSeconds, maxQueue, timeoutMs, lang, trim, tmpDir, log, spawn });
    this.waiting = []; this.running = false;
    this.counts = { done: 0, failed: 0, busy: 0, audioSec: 0, workMs: 0, lastMs: 0 };
  }
  get on() { return !!(this.cli && this.model); }
  get stats() {
    const c = this.counts;
    return { on: this.on, queue: this.waiting.length, running: this.running, done: c.done, failed: c.failed, busy: c.busy,
      lastMs: c.lastMs, speed: c.audioSec > 0 ? +(c.workMs / 1000 / c.audioSec).toFixed(2) : null };   // speed: seconds of work per second of voice
  }

  // -> { text, seconds, cut, ms }   (text '' = nothing said). signal: the caller stopped waiting (dropped if not started yet)
  transcribe(buf, { signal } = {}) {
    if (!this.on) return Promise.reject(new BridgeError(503, 'STT_OFF', 'voice notes are not set up on this server'));
    if (!buf || !buf.length) return Promise.reject(new BridgeError(400, 'NO_AUDIO', 'no audio'));
    if (this.waiting.length >= this.maxQueue) { this.counts.busy++; return Promise.reject(new BridgeError(429, 'STT_BUSY', 'too many voice notes waiting, try later')); }
    return new Promise((resolve, reject) => { this.waiting.push({ buf, resolve, reject, signal }); this.#next(); });
  }

  async #next() {
    if (this.running) return;
    let job = this.waiting.shift();
    while (job && job.signal?.aborted) { job.reject(new BridgeError(499, 'GONE', 'nobody is waiting')); job = this.waiting.shift(); }
    if (!job) return;
    this.running = true;
    const t0 = Date.now();
    try {
      const r = await this.#run(job.buf);
      const ms = Date.now() - t0;
      this.counts.done++; this.counts.lastMs = ms; this.counts.audioSec += r.seconds; this.counts.workMs += ms;
      job.resolve({ ...r, ms });
    } catch (e) {
      this.counts.failed++;
      this.log?.warn('voice note failed', { error: e.message });
      job.reject(e instanceof BridgeError ? e : new BridgeError(502, 'STT_FAILED', 'could not hear this voice note'));
    } finally {
      this.running = false;
      setImmediate(() => this.#next());
    }
  }

  async #run(buf) {
    const dir = fs.mkdtempSync(path.join(this.tmpDir, 'stt-'));
    try {
      const src = path.join(dir, 'in'), wav = path.join(dir, 'a.wav');
      fs.writeFileSync(src, buf, { mode: 0o600 });
      // anything WhatsApp / Messenger / Telegram sends (opus, aac, mp3, amr...) -> 16 kHz mono wav, the first maxSeconds only
      await this.#exec(this.ffmpeg, ['-nostdin', '-hide_banner', '-loglevel', 'error', '-i', src, '-t', String(this.maxSeconds + 1), '-vn',
        '-ar', '16000', '-ac', '1', '-c:a', 'pcm_s16le', '-y', wav]);
      const size = fs.statSync(wav).size;
      const seconds = Math.max(0, (size - 44) / 32000);
      // how long the original is, to say it was cut (ffmpeg stops reading at -t)
      const cut = seconds >= this.maxSeconds;
      if (seconds < 0.4) return { text: '', seconds: +seconds.toFixed(1), cut: false };
      // the better model for a short one; the fast one for a long one, or while others wait
      const fast = !!this.fastModel && (seconds > this.fastAfter || this.waiting.length > 0);
      const args = ['-m', fast ? this.fastModel : this.model, '-f', wav, '-l', this.lang, '-t', String(this.threads), '-nt', '-np',
        '-bs', String(this.beam), '-bo', String(Math.max(1, this.beam))];
      if (this.trim) args.push('-ac', String(Math.min(1500, Math.ceil(seconds * 50) + 64)));   // encode its own length, not 30 s
      if (this.vadModel) args.push('--vad', '-vm', this.vadModel);
      const out = await this.#exec(this.cli, args);
      return { text: clean(out), seconds: +seconds.toFixed(1), cut, model: fast ? 'fast' : 'main' };
    } finally {
      fs.rmSync(dir, { recursive: true, force: true });
    }
  }

  #exec(cmd, args) {
    return new Promise((resolve, reject) => {
      let p;
      try { p = this.spawn(cmd, args, { stdio: ['ignore', 'pipe', 'pipe'] }); } catch (e) { return reject(e); }
      try { if (p.pid) os.setPriority(p.pid, 19); } catch { }   // the lowest: WhatsApp first
      let out = '', err = '';
      p.stdout.on('data', d => { if (out.length < 200000) out += d; });
      p.stderr.on('data', d => { if (err.length < 4000) err += d; });
      const timer = setTimeout(() => { try { p.kill('SIGKILL'); } catch { } reject(new BridgeError(504, 'STT_TIMEOUT', 'the voice note took too long')); }, this.timeoutMs);
      p.on('error', e => { clearTimeout(timer); reject(e); });
      p.on('close', code => {
        clearTimeout(timer);
        if (code === 0) resolve(out);
        else reject(new Error(`${path.basename(cmd)} exited ${code}: ${err.trim().split('\n').pop() || ''}`.slice(0, 300)));
      });
    });
  }
}
