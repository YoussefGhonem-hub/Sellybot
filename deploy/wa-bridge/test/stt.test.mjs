// Voice notes -> words (stt.mjs) on a pretend ffmpeg + Whisper: one at a time, a short queue, what Whisper invents in silence.
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { Stt, clean } from '../src/stt.mjs';
import { fakeSpawn } from './fake-stt.mjs';

const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'stt-test-'));
const make = (o = {}, s = {}) => { const spawn = fakeSpawn(o); return { spawn, stt: new Stt({ cli: '/opt/whisper-cli', model: '/opt/m.bin', tmpDir, spawn, ...s }) }; };
const audio = Buffer.from('OggS fake voice');

test('off until a Whisper and a model are set', async () => {
  const stt = new Stt({ tmpDir });
  assert.equal(stt.on, false);
  await assert.rejects(stt.transcribe(audio), e => e.code === 'STT_OFF' && e.status === 503);
});

test('a voice note: ffmpeg to 16 kHz mono, Whisper in Arabic at the settings asked, the words back', async () => {
  const { spawn, stt } = make({ seconds: 7.5 }, { threads: 2, beam: 1, maxSeconds: 120 });
  const r = await stt.transcribe(audio);
  assert.equal(r.text, 'عايز أطلب التيشيرت الأبيض'); assert.equal(r.seconds, 7.5); assert.equal(r.cut, false); assert.ok(r.ms >= 0);
  const [ff, wh] = spawn.o.calls;
  assert.match(ff.cmd, /ffmpeg/); assert.deepEqual(ff.args.slice(ff.args.indexOf('-ar'), ff.args.indexOf('-ar') + 4), ['-ar', '16000', '-ac', '1']);
  assert.equal(ff.args[ff.args.indexOf('-t') + 1], '121');
  assert.equal(wh.cmd, '/opt/whisper-cli');
  for (const [k, v] of [['-m', '/opt/m.bin'], ['-l', 'ar'], ['-t', '2'], ['-bs', '1']]) assert.equal(wh.args[wh.args.indexOf(k) + 1], v);
  assert.equal(fs.readdirSync(tmpDir).length, 0, 'nothing left on disk');
  assert.equal(stt.stats.done, 1); assert.ok(stt.stats.speed !== null);
});

test('Whisper encodes the voice note\'s own length (-ac), and a long one, or one while others wait, gets the fast model', async () => {
  const opts = { fastModel: '/opt/base.bin', fastAfter: 12 };
  const short = make({ seconds: 8.4 }, opts);
  assert.equal((await short.stt.transcribe(audio)).model, 'main');
  const a = short.spawn.o.calls[1].args;
  assert.equal(a[a.indexOf('-m') + 1], '/opt/m.bin'); assert.equal(a[a.indexOf('-ac') + 1], String(Math.ceil(8.4 * 50) + 64));
  const long = make({ seconds: 20 }, opts);
  assert.equal((await long.stt.transcribe(audio)).model, 'fast');
  assert.equal(long.spawn.o.calls[1].args[long.spawn.o.calls[1].args.indexOf('-m') + 1], '/opt/base.bin');
  const busy = make({ seconds: 5, delay: 30 }, opts);
  const [x, y] = await Promise.all([busy.stt.transcribe(audio), busy.stt.transcribe(audio)]);
  assert.equal(x.model, 'fast'); assert.equal(y.model, 'main');   // the first had the second waiting behind it; the second, nobody
  const three = make({ seconds: 5, delay: 30 }, opts);
  const r = await Promise.all([three.stt.transcribe(audio), three.stt.transcribe(audio), three.stt.transcribe(audio)]);
  assert.deepEqual(r.map(z => z.model), ['fast', 'fast', 'main']);
  const none = make({ seconds: 30 });
  assert.equal((await none.stt.transcribe(audio)).model, 'main');    // no fast model set: always the main one
  const full = make({ seconds: 40 }, { trim: false });
  assert.equal(full.spawn.o.calls.length, 0); await full.stt.transcribe(audio);
  assert.equal(full.spawn.o.calls[1].args.includes('-ac'), false);
});

test('a long one is cut at maxSeconds and says so; a silent one is never sent to Whisper', async () => {
  const long = make({ seconds: 61 }, { maxSeconds: 60 });
  assert.equal((await long.stt.transcribe(audio)).cut, true);
  const quiet = make({ seconds: 0.2 });
  const r = await quiet.stt.transcribe(audio);
  assert.equal(r.text, ''); assert.equal(quiet.spawn.o.calls.length, 1, 'only ffmpeg ran');
});

test('one at a time; past the queue it is busy; a caller that left is dropped before it runs', async () => {
  const { spawn, stt } = make({ delay: 40 }, { maxQueue: 2 });
  const a = stt.transcribe(audio), b = stt.transcribe(audio);   // a runs, b waits
  const gone = new AbortController();
  const c = stt.transcribe(audio, { signal: gone.signal });   // waits too (queue: b, c)
  await assert.rejects(stt.transcribe(audio), e => e.code === 'STT_BUSY' && e.status === 429);
  assert.equal(stt.stats.running, true); assert.equal(stt.stats.queue, 2);
  gone.abort();
  await a; await b;
  await assert.rejects(c, e => e.code === 'GONE');
  assert.equal(spawn.o.calls.filter(x => !/ffmpeg/.test(x.cmd)).length, 2, 'Whisper ran twice, never at the same time');
  assert.equal(stt.stats.busy, 1);
});

test('Whisper failing is STT_FAILED, and the next one still works', async () => {
  const { spawn, stt } = make({ fail: true });
  await assert.rejects(stt.transcribe(audio), e => e.code === 'STT_FAILED' && e.status === 502);
  spawn.o.fail = false;
  assert.equal((await stt.transcribe(audio)).text, 'عايز أطلب التيشيرت الأبيض');
  assert.equal(stt.stats.failed, 1);
});

test('what Whisper invents in silence or music is dropped', () => {
  assert.equal(clean('ترجمة نانسي قنقر'), '');
  assert.equal(clean('[موسيقى]\nاشتركوا في القناة'), '');
  assert.equal(clean('السلام عليكم\nشكرا على المشاهدة'), 'السلام عليكم');
  assert.equal(clean(' عايز  أعرف [موسيقى] السعر \n بكام؟ '), 'عايز أعرف السعر بكام؟');
  assert.equal(clean('x'.repeat(3000)).length, 2000);
});
