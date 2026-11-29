// A pretend ffmpeg + whisper-cli for the tests: ffmpeg writes a wav of `seconds` (the last argument is the output), Whisper
// prints `words`. Every call is recorded in `calls`; `delay` slows Whisper down, `fail` makes it exit 1.
import { EventEmitter } from 'node:events';
import { PassThrough } from 'node:stream';
import fs from 'node:fs';

export function fakeSpawn(opts = {}) {
  const o = { seconds: 3, words: 'عايز أطلب التيشيرت الأبيض', delay: 5, fail: false, calls: [], ...opts };
  const spawn = (cmd, args) => {
    o.calls.push({ cmd, args });
    const p = new EventEmitter();
    p.stdout = new PassThrough(); p.stderr = new PassThrough(); p.pid = 0; p.kill = () => { };
    setTimeout(() => {
      if (/ffmpeg/.test(cmd)) {
        fs.writeFileSync(args[args.length - 1], Buffer.alloc(44 + Math.round(o.seconds * 32000)));
        p.emit('close', 0);
      } else if (o.fail) {
        p.stderr.write('whisper: bad model\n'); p.emit('close', 1);
      } else {
        p.stdout.write(o.words); p.stdout.end(); p.emit('close', 0);
      }
    }, /ffmpeg/.test(cmd) ? 1 : o.delay);
    return p;
  };
  return Object.assign(spawn, { o });
}
