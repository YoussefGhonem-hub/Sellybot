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
const mark = id => `/* sellybot: pairing code fix ${id} */`;   // each patch its own, so one done doesn't hide another

const patches = [
  {
    // the code request itself came back 400 bad-request (bridge log 2026-12-07 13:34, after the nonce fix): WhatsApp checks
    // companion_platform_display, which must be "Browser (OS)" with a common OS (whatsmeow PairPhone's doc). Ours was
    // "Chrome (Sellybot)". Only the code request changes: a QR link still shows our name under «الأجهزة المرتبطة».
    id: 'display',
    file: 'socket.js',
    from: /(tag: 'companion_platform_display',\s*attrs: \{\},\s*content: )`\$\{browser\[1\]\} \(\$\{browser\[0\]\}\)`/,
    to: "$1" + mark('display') + " `${browser[1]} (${['Mac OS', 'Windows', 'Linux', 'Ubuntu'].includes(browser[0]) ? browser[0] : 'Linux'})`",
  },
  {
    id: 'nonce',
    file: 'socket.js',
    from: /(tag: 'link_code_pairing_nonce',\s*attrs: \{\},\s*content: )'0'/,
    to: `$1${mark('nonce')} Buffer.alloc(1)`,
  },
  {
    id: 'stage',
    file: 'messages-recv.js',
    from: /(case 'link_code_companion_reg':\s*const linkCodeCompanionReg = getBinaryNodeChild\(node, 'link_code_companion_reg'\);)/,
    // the notification right after companion_hello carries only the pairing ref: wait for the one sent when the code is typed
    to: `$1\n                ${mark('stage')} if (!getBinaryNodeChildBuffer(linkCodeCompanionReg, 'primary_identity_pub')) break;`,
  },
  // A number that stayed «linked» and went deaf (2026-12-16, store 213; 1882 drops in the two servers' logs, every one of them
  // stream:error <ack class="status">): WhatsApp now sends contacts' statuses as their own <status> stanza, which rc14 never acks.
  // WhatsApp drops the connection 50 minutes later and sends them all again; once over 100 things wait, the single offline_batch below
  // brings the same statuses every time and WhatsApp holds every new message behind them. Only linking again cleared it.
  // Fixed upstream in 7.0.1 (PR 2958) and 7.1.1+ (PR 3014); here as two small patches until the library is upgraded.
  {
    // statuses are never used here, so a plain ack (what whatsmeow does), without decrypting them
    id: 'status',
    file: 'messages-recv.js',
    from: /(\n    ws\.on\('CB:notification', async \(node\) => \{)/,
    to: `\n    ${mark('status')} ws.on('CB:status', (node) => { sendMessageAck(node).catch(error => onUnexpectedError(error, 'acking status')); });$1`,
  },
  {
    // WhatsApp hands over what waited one batch per request, and holds live messages until the end marker: keep asking, 100 ms after
    // the last one of a batch (WhatsApp Web's own pace)
    id: 'offline',
    file: 'socket.js',
    from: /    ws\.on\('CB:ib,,offline_preview', async \(node\) => \{\s*logger\.info\('offline preview received', JSON\.stringify\(node\)\);\s*await sendNode\(\{\s*tag: 'ib',\s*attrs: \{\},\s*content: \[\{ tag: 'offline_batch', attrs: \{ count: '100' \} \}\]\s*\}\);\s*\}\);/,
    to: `    ${mark('offline')}
    let sbCatchUp = false, sbTimer;
    const sbStop = () => { sbCatchUp = false; clearTimeout(sbTimer); };
    const sbNext = () => { clearTimeout(sbTimer); sbTimer = setTimeout(() => { if (sbCatchUp && ws.isOpen) void sbAsk(); }, 100); };
    const sbAsk = async () => {
        try { await sendNode({ tag: 'ib', attrs: {}, content: [{ tag: 'offline_batch', attrs: { count: '100' } }] }); }
        catch (error) { logger.warn({ error }, 'failed to request offline batch'); if (sbCatchUp && ws.isOpen) sbNext(); }
    };
    ws.on('frame', (f) => { if (sbCatchUp && f && f.attrs && f.attrs.offline !== undefined) sbNext(); });
    ws.on('CB:ib,,offline', sbStop);
    ws.on('close', sbStop);
    ws.on('CB:ib,,offline_preview', async () => { sbStop(); sbCatchUp = true; await sbAsk(); });`,
  },
];

export function patchBaileys(dir = root) {
  const done = [];
  for (const p of patches) {
    const f = path.join(dir, p.file);
    const src = fs.readFileSync(f, 'utf8');
    if (src.includes(MARK + ' ')) throw new Error(`patch-baileys: ${p.file} has the old patch: reinstall (npm ci)`);
    if (src.includes(mark(p.id))) { done.push(`${p.id}: already`); continue; }
    if (!p.from.test(src)) throw new Error(`patch-baileys: ${p.id} (${p.file}) no longer looks as expected (Baileys changed?) — see scripts/patch-baileys.mjs`);
    fs.writeFileSync(f, src.replace(p.from, p.to));
    done.push(`${p.id}: patched`);
  }
  return done;
}

// true when every fix is in the installed library (the bridge logs a warning at start otherwise)
export function baileysPatched(dir = root) {
  try { return patches.every(p => fs.readFileSync(path.join(dir, p.file), 'utf8').includes(mark(p.id))); } catch { return false; }
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  console.log(patchBaileys().join('\n'));
}
