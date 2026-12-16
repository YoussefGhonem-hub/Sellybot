// The pairing code fixes inside Baileys (scripts/patch-baileys.mjs): installed by npm ci; the code request carries a display name
// WhatsApp accepts ("Browser (OS)") and the nonce as one zero byte.
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createRequire } from 'node:module';
import { patchBaileys, baileysPatched } from '../scripts/patch-baileys.mjs';

const lib = path.join(path.dirname(createRequire(import.meta.url).resolve('@whiskeysockets/baileys')), 'Socket');
const read = f => fs.readFileSync(path.join(lib, f), 'utf8');

// the library as npm ships it: every patch taken out again
const unpatch = s => s
  .replace(/\/\* sellybot: pairing code fix display \*\/ `\$\{browser\[1\]\} \(\$\{\[[^\]]*\]\.includes\(browser\[0\]\) \? browser\[0\] : 'Linux'\}\)`/, '`${browser[1]} (${browser[0]})`')
  .replace(/\/\* sellybot: pairing code fix nonce \*\/ Buffer\.alloc\(1\)/, "'0'")
  .replace(/\n\s*\/\* sellybot: pairing code fix stage \*\/ if \(!getBinaryNodeChildBuffer\(linkCodeCompanionReg, 'primary_identity_pub'\)\) break;/, '')
  .replace(/\n    \/\* sellybot: pairing code fix status \*\/.*/, '')
  .replace(/    \/\* sellybot: pairing code fix offline \*\/[\s\S]*?sbCatchUp = true; await sbAsk\(\); \}\);/, `    ws.on('CB:ib,,offline_preview', async (node) => {
        logger.info('offline preview received', JSON.stringify(node));
        await sendNode({
            tag: 'ib',
            attrs: {},
            content: [{ tag: 'offline_batch', attrs: { count: '100' } }]
        });
    });`);

test('npm ci left the library patched', () => {
  assert.equal(baileysPatched(), true);
  const s = read('socket.js');
  assert.match(s, /link_code_pairing_nonce',\s*attrs: \{\},\s*content: \/\* sellybot: pairing code fix nonce \*\/ Buffer\.alloc\(1\)/);
  assert.doesNotMatch(s, /link_code_pairing_nonce',\s*attrs: \{\},\s*content: '0'/);
  assert.match(s, /companion_platform_display',\s*attrs: \{\},\s*content: \/\* sellybot: pairing code fix display \*\//);
  assert.match(read('messages-recv.js'), /pairing code fix stage \*\/ if \(!getBinaryNodeChildBuffer/);
});

test('the patch applies to a clean copy once, and a changed library fails the install', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'bl-'));
  for (const f of ['socket.js', 'messages-recv.js']) fs.writeFileSync(path.join(dir, f), unpatch(read(f)));
  assert.doesNotMatch(fs.readFileSync(path.join(dir, 'socket.js'), 'utf8'), /sellybot/);
  assert.equal(baileysPatched(dir), false);
  assert.deepEqual(patchBaileys(dir), ['display: patched', 'nonce: patched', 'stage: patched', 'status: patched', 'offline: patched']);
  assert.equal(baileysPatched(dir), true);
  assert.equal(fs.readFileSync(path.join(dir, 'socket.js'), 'utf8'), read('socket.js'));
  assert.deepEqual(patchBaileys(dir), ['display: already', 'nonce: already', 'stage: already', 'status: already', 'offline: already']);
  fs.writeFileSync(path.join(dir, 'socket.js'), 'nothing like it');
  assert.throws(() => patchBaileys(dir), /display \(socket\.js\) no longer looks as expected/);
  fs.writeFileSync(path.join(dir, 'socket.js'), "content: /* sellybot: pairing code fix */ Buffer.alloc(1)");
  assert.throws(() => patchBaileys(dir), /old patch/);
  fs.rmSync(dir, { recursive: true, force: true });
});

test('the display name WhatsApp sees is "Chrome (Linux)" for our browser, a known OS is kept', () => {
  const m = /companion_platform_display',\s*attrs: \{\},\s*content: \/\* sellybot: pairing code fix display \*\/ (`[^`]*`)/.exec(read('socket.js'));
  assert.ok(m);
  const display = browser => new Function('browser', `return ${m[1]}`)(browser);
  assert.equal(display(['Sellybot', 'Chrome', '1.0.0']), 'Chrome (Linux)');
  assert.equal(display(['Mac OS', 'Safari', '14.4.1']), 'Safari (Mac OS)');
  assert.equal(display(['Windows', 'Edge', '10']), 'Edge (Windows)');
});

test('the nonce goes out as one raw zero byte (WhatsApp Web / whatsmeow), not the text "0"', async () => {
  const { encodeBinaryNode } = await import('@whiskeysockets/baileys');
  const enc = c => Buffer.from(encodeBinaryNode({ tag: 'link_code_pairing_nonce', attrs: {}, content: c })).toString('hex');
  assert.match(enc(Buffer.alloc(1)), /fc0100$/);       // BINARY_8, length 1, 0x00
  assert.doesNotMatch(enc('0'), /fc0100$/);            // the text '0' became a packed token instead
});
