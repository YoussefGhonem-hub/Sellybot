// Pictures and voice notes customers send, kept on disk for a few hours so Sellybot can fetch them by a signed link
// (sign.mjs mediaUrl): the assistant looks at the pictures, /stt hears the voice notes, «محادثاتي» plays them.
import fs from 'node:fs';
import path from 'node:path';

const EXT = { 'image/jpeg': 'jpg', 'image/png': 'png', 'image/webp': 'webp', 'image/gif': 'gif',
  'audio/ogg': 'ogg', 'audio/mpeg': 'mp3', 'audio/mp4': 'm4a', 'audio/aac': 'aac', 'audio/amr': 'amr', 'audio/webm': 'weba' };
const MIME = Object.fromEntries(Object.entries(EXT).map(([m, e]) => [e, m]));
// a merchant's file for their assistant (parse.mjs docExt): kept by its own kind, served as a plain download
const DOCS = { pdf: 'application/pdf', docx: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
  xlsx: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet', csv: 'text/csv', txt: 'text/plain', md: 'text/markdown',
  xls: 'application/vnd.ms-excel', doc: 'application/msword' };

// A picture we send: WhatsApp shows a WebP sent as a photo to nobody (the «متجري» pictures are all WebP), so it goes out as
// a JPEG on white. sharp comes with Baileys; without it the picture goes as it is and the reason comes back for the log.
let sharpP = null;
export function isWebp(buf, mimetype) {
  return /webp/i.test(String(mimetype || '')) || (Buffer.isBuffer(buf) && buf.length > 12 && buf.toString('ascii', 0, 4) === 'RIFF' && buf.toString('ascii', 8, 12) === 'WEBP');
}
export async function photoForWhatsApp(buf, mimetype) {
  if (!Buffer.isBuffer(buf) || !isWebp(buf, mimetype)) return { buffer: buf, mimetype };
  try {
    if (!sharpP) sharpP = import('sharp').then(m => m.default || m);
    const sharp = await sharpP;
    return { buffer: await sharp(buf).flatten({ background: '#ffffff' }).jpeg({ quality: 85 }).toBuffer(), mimetype: 'image/jpeg' };
  } catch (e) { return { buffer: buf, mimetype, error: e.message }; }
}

export class MediaStore {
  constructor(dir, ttlMs = 6 * 3600 * 1000, now = Date.now) {
    this.dir = dir; this.ttl = ttlMs; this.now = now;
    fs.mkdirSync(dir, { recursive: true, mode: 0o700 });
  }
  static safe(s) { return String(s || '').replace(/[^A-Za-z0-9_-]/g, '').slice(0, 80); }
  // -> the file name ("<id>.jpg") under the instance's folder; doc: a file's own kind (pdf, xlsx…)
  save(instance, id, buf, mime, doc) {
    const ext = doc && DOCS[doc] ? doc : EXT[String(mime || '').split(';')[0].trim()] || 'jpg';
    const inst = MediaStore.safe(instance), file = `${MediaStore.safe(id) || 'm' + this.now()}.${ext}`;
    const d = path.join(this.dir, inst);
    fs.mkdirSync(d, { recursive: true, mode: 0o700 });
    fs.writeFileSync(path.join(d, file), buf, { mode: 0o600 });
    return file;
  }
  // { file, mime } or null
  get(instance, file) {
    const inst = MediaStore.safe(instance), m = /^([A-Za-z0-9_-]{1,80})\.(jpg|png|webp|gif|ogg|mp3|m4a|aac|amr|weba|pdf|docx|xlsx|csv|txt|md|xls|doc)$/.exec(String(file || ''));
    if (!inst || !m) return null;
    const p = path.join(this.dir, inst, file);
    try { const st = fs.statSync(p); if (this.now() - st.mtimeMs > this.ttl) return null; } catch { return null; }
    return { file: p, mime: MIME[m[2]] || DOCS[m[2]] };
  }
  dropInstance(instance) { fs.rmSync(path.join(this.dir, MediaStore.safe(instance)), { recursive: true, force: true }); }
  sweep() {
    let n = 0;
    for (const inst of safeList(this.dir)) for (const f of safeList(path.join(this.dir, inst))) {
      const p = path.join(this.dir, inst, f);
      try { if (this.now() - fs.statSync(p).mtimeMs > this.ttl) { fs.rmSync(p, { force: true }); n++; } } catch { }
    }
    return n;
  }
}

function safeList(d) { try { return fs.readdirSync(d); } catch { return []; } }
