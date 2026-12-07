// The pairing code fix inside Baileys (scripts/patch-baileys.mjs): installed by npm ci, the nonce goes out as one zero byte.
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { createRequire } from 'node:module';
import { patchBaileys, baileysPatched } from '../scripts/patch-baileys.mjs';

const lib = path.join(path.dirname(createRequire(import.meta.url).resolve('@whiskeysockets/baileys')), 'Socket');

test('npm ci left the library patched', () => {
  assert.equal(baileysPatched(), true);
  const s = fs.readFileSync(path.join(lib, 'socket.js'), 'utf8');
  assert.match(s, /link_code_pairing_nonce',\s*attrs: \{\},\s*content: \/\* sellybot: pairing code fix \*\/ Buffer\.alloc\(1\)/);
  assert.doesNotMatch(s, /link_code_pairing_nonce',\s*attrs: \{\},\s*content: '0'/);
});

test('the patch applies to a clean copy once, and a changed library fails the install', () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'bl-'));
  const clean = f => fs.readFileSync(path.join(lib, f), 'utf8').replace(/\/\* sellybot: pairing code fix \*\/ Buffer\.alloc\(1\)/, "'0'")
    .replace(/\n\s*\/\* sellybot: pairing code fix \*\/ if \(!getBinaryNodeChildBuffer\(linkCodeCompanionReg, 'primary_identity_pub'\)\) break;/, '');
  for (const f of ['socket.js', 'messages-recv.js']) fs.writeFileSync(path.join(dir, f), clean(f));
  assert.equal(baileysPatched(dir), false);
  assert.deepEqual(patchBaileys(dir), ['socket.js: patched', 'messages-recv.js: patched']);
  assert.equal(baileysPatched(dir), true);
  assert.deepEqual(patchBaileys(dir), ['socket.js: already', 'messages-recv.js: already']);
  fs.writeFileSync(path.join(dir, 'socket.js'), 'nothing like it');
  fs.writeFileSync(path.join(dir, 'messages-recv.js'), 'nothing like it');
  assert.throws(() => patchBaileys(dir), /no longer looks as expected/);
  fs.rmSync(dir, { recursive: true, force: true });
});

test('the nonce goes out as one raw zero byte (WhatsApp Web / whatsmeow), not the text "0"', async () => {
  const { encodeBinaryNode } = await import('@whiskeysockets/baileys');
  const enc = c => Buffer.from(encodeBinaryNode({ tag: 'link_code_pairing_nonce', attrs: {}, content: c })).toString('hex');
  assert.match(enc(Buffer.alloc(1)), /fc0100$/);       // BINARY_8, length 1, 0x00
  assert.doesNotMatch(enc('0'), /fc0100$/);            // the text '0' became a packed token instead
});
