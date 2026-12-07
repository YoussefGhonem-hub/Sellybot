// Linking with a code («اربط بكود» — the owner's phone can't scan a QR shown on its own screen) never worked on our bridge:
// 22 codes asked between 2026-12-01 and 2026-12-07, none linked, every link was a QR scan. Baileys 7.0.0-rc14 (and 7.1.1, the latest
// on 2026-12-07) builds the companion_hello stanza with link_code_pairing_nonce = the text '0' (byte 0x30); WhatsApp Web and
// whatsmeow (tulir/whatsmeow pair-code.go) send one zero byte, and the phone refuses the link otherwise ("couldn't link device").
// It also reads the primary_hello keys from the first link_code_companion_reg notification, which comes right after the code is asked
// and has none of them. Upstream fix not released yet: https://github.com/WhiskeySockets/Baileys/pull/2872 (its 3rd change, the
// registration handshake on a reconnect before pairing ends, is left out: our bridge starts such a connection clean, session.mjs).
// npm ci runs this (package.json "postinstall"); it fails the install when the library no longer looks as expected, so an update
// that moved the code is noticed instead of shipping a bridge whose codes silently fail again. Run again: a no-op.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', 'node_modules', '@whiskeysockets', 'baileys', 'lib', 'Socket');
const MARK = '/* sellybot: pairing code fix */';

const patches = [
  {
    file: 'socket.js',
    from: /(tag: 'link_code_pairing_nonce',\s*attrs: \{\},\s*content: )'0'/,
    to: `$1${MARK} Buffer.alloc(1)`,
  },
  {
    file: 'messages-recv.js',
    from: /(case 'link_code_companion_reg':\s*const linkCodeCompanionReg = getBinaryNodeChild\(node, 'link_code_companion_reg'\);)/,
    // the notification right after companion_hello carries only the pairing ref: wait for the one sent when the code is typed
    to: `$1\n                ${MARK} if (!getBinaryNodeChildBuffer(linkCodeCompanionReg, 'primary_identity_pub')) break;`,
  },
];

export function patchBaileys(dir = root) {
  const done = [];
  for (const p of patches) {
    const f = path.join(dir, p.file);
    const src = fs.readFileSync(f, 'utf8');
    if (src.includes(MARK)) { done.push(`${p.file}: already`); continue; }
    if (!p.from.test(src)) throw new Error(`patch-baileys: ${p.file} no longer looks as expected (Baileys changed?) — see scripts/patch-baileys.mjs`);
    fs.writeFileSync(f, src.replace(p.from, p.to));
    done.push(`${p.file}: patched`);
  }
  return done;
}

// true when both fixes are in the installed library (the bridge logs a warning at start otherwise)
export function baileysPatched(dir = root) {
  try { return patches.every(p => fs.readFileSync(path.join(dir, p.file), 'utf8').includes(MARK)); } catch { return false; }
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  console.log(patchBaileys().join('\n'));
}
