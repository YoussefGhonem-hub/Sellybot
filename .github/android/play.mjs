// Google Play Developer API for the Android app's pipeline (.github/workflows/android-play.yml, docs: .github/ANDROID-PLAY.md).
// Node 18+, no packages. It never prints the key or the token.
//
// The service account key (JSON) comes from the environment: PLAY_KEY_PATH (a file) or PLAY_KEY_JSON (its text).
// The app: PLAY_PACKAGE (default online.sellybot.app).
//
// Commands:
//   node play.mjs tracks                          every track and its releases (nothing is changed)
//   node play.mjs next-code [step]                the next versionCode: the highest Play has ever had + step (default 1)
//   node play.mjs upload <aab> <track> [notes]    uploads the bundle and makes it the track's release (internal: at once, no review)
//   node play.mjs promote <code|latest> [notes]   sends a versionCode already on Play (latest = the newest on internal) to
//                                                 production, full rollout. Google reviews it; it goes live by itself afterwards.
import crypto from "node:crypto"; import fs from "node:fs";

const PKG = process.env.PLAY_PACKAGE || "online.sellybot.app";
const API = "https://androidpublisher.googleapis.com/androidpublisher/v3/applications/" + PKG;
const UPLOAD = "https://androidpublisher.googleapis.com/upload/androidpublisher/v3/applications/" + PKG;
const sleep = ms => new Promise(r => setTimeout(r, ms));
const die = m => { console.error("ERROR: " + m); process.exit(1); };

function key() {
  const t = process.env.PLAY_KEY_JSON || (process.env.PLAY_KEY_PATH && fs.readFileSync(process.env.PLAY_KEY_PATH, "utf8"));
  if (!t) die("PLAY_KEY_PATH (or PLAY_KEY_JSON) is needed");
  const k = JSON.parse(t);
  if (k.type !== "service_account" || !k.private_key || !k.client_email) die("that isn't a service account key");
  return k;
}
let tk = null, tkAt = 0;
async function token() {
  if (tk && Date.now() - tkAt < 40 * 60e3) return tk;
  const k = key(), now = Math.floor(Date.now() / 1000), b64 = o => Buffer.from(JSON.stringify(o)).toString("base64url");
  const data = b64({ alg: "RS256", typ: "JWT" }) + "." + b64({ iss: k.client_email, scope: "https://www.googleapis.com/auth/androidpublisher",
    aud: "https://oauth2.googleapis.com/token", iat: now, exp: now + 3600 });
  const jwt = data + "." + crypto.createSign("RSA-SHA256").update(data).sign(k.private_key).toString("base64url");
  const r = await fetch("https://oauth2.googleapis.com/token", { method: "POST", headers: { "Content-Type": "application/x-www-form-urlencoded" },
    body: "grant_type=" + encodeURIComponent("urn:ietf:params:oauth:grant-type:jwt-bearer") + "&assertion=" + jwt });
  const j = await r.json().catch(() => ({}));
  if (!j.access_token) die("Google refused the key: " + r.status + " " + (j.error || "") + " " + (j.error_description || ""));
  tk = j.access_token; tkAt = Date.now(); return tk;
}
async function api(method, url, body, type) {
  for (let i = 0; ; i++) {
    const headers = { Authorization: "Bearer " + await token() };
    if (body !== undefined) headers["Content-Type"] = type || "application/json";
    const r = await fetch(url, { method, headers, body: body === undefined ? undefined : (type ? body : JSON.stringify(body)) });
    const t = await r.text(); let j = null; try { j = t ? JSON.parse(t) : null; } catch { }
    if ((r.status === 429 || r.status >= 500) && i < 4) { await sleep(5000 * (i + 1)); continue; }
    if (!r.ok) {
      const m = (j && j.error && (j.error.message || j.error.status)) || t.slice(0, 300);
      die(`${method} ${url.replace(/^https:\/\/[^/]+/, "").split("?")[0]} -> ${r.status} ${m}` +
        (r.status === 403 ? "\n  (the service account isn't on this app in Play Console › Users and permissions, or lacks a release permission)" : ""));
    }
    return j;
  }
}

// One edit = one change set: open, change, commit (or delete when only reading).
const edit = {
  open: async () => (await api("POST", API + "/edits", {})).id,
  commit: id => api("POST", `${API}/edits/${id}:commit`, {}),
  drop: id => api("DELETE", `${API}/edits/${id}`),
};
const notesOf = (t, lang) => t ? [{ language: lang || "ar", text: t.slice(0, 500) }] : undefined;

async function tracks(id) { return (await api("GET", `${API}/edits/${id}/tracks`)).tracks || []; }
async function highest(id) {
  let max = 0;
  for (const b of (await api("GET", `${API}/edits/${id}/bundles`)).bundles || []) max = Math.max(max, b.versionCode || 0);
  for (const t of await tracks(id)) for (const r of t.releases || []) for (const c of r.versionCodes || []) max = Math.max(max, +c);
  return max;
}

const [cmd, a1, a2, a3] = process.argv.slice(2);
if (cmd === "tracks") {
  const id = await edit.open();
  for (const t of await tracks(id)) console.log(t.track.padEnd(12), (t.releases || []).map(r => `${r.status} ${r.versionCodes || "-"} ${r.name || ""}`).join(" | ") || "(empty)");
  console.log("highest versionCode on Play:", await highest(id));
  await edit.drop(id);
} else if (cmd === "next-code") {
  const step = Math.max(1, parseInt(a1 || "1", 10) || 1), id = await edit.open();
  const n = await highest(id); await edit.drop(id);
  console.log(n + step);
} else if (cmd === "upload") {
  const file = a1, track = a2;
  if (!file || !fs.existsSync(file)) die("no bundle at " + file);
  if (!["internal", "alpha", "beta", "production"].includes(track)) die("track must be internal, alpha, beta or production");
  const id = await edit.open(), t0 = Date.now();
  const b = await api("POST", `${UPLOAD}/edits/${id}/bundles?uploadType=media`, fs.readFileSync(file), "application/octet-stream");
  console.log(`uploaded versionCode ${b.versionCode} (${Math.round(fs.statSync(file).size / 1048576)} MB, ${Math.round((Date.now() - t0) / 1000)} s)`);
  await api("PUT", `${API}/edits/${id}/tracks/${track}`, { track, releases: [{ versionCodes: [String(b.versionCode)], status: "completed", releaseNotes: notesOf(a3) }] });
  await edit.commit(id);
  console.log(`versionCode ${b.versionCode} is the ${track} release now`);
} else if (cmd === "promote") {
  if (!a1) die("which versionCode? a number, or latest");
  const id = await edit.open();
  let code = a1;
  if (code === "latest") {
    const it = (await tracks(id)).find(t => t.track === "internal");
    const codes = (it && it.releases || []).flatMap(r => r.versionCodes || []).map(Number);
    if (!codes.length) { await edit.drop(id); die("nothing on internal testing to promote"); }
    code = String(Math.max(...codes));
  }
  if (!/^\d+$/.test(code)) { await edit.drop(id); die("versionCode must be a number"); }
  const prod = (await tracks(id)).find(t => t.track === "production");
  const live = (prod && prod.releases || []).flatMap(r => r.versionCodes || []).map(Number);
  if (live.length && Math.max(...live) >= +code) { await edit.drop(id); die(`production already has versionCode ${Math.max(...live)}; ${code} isn't newer`); }
  await api("PUT", `${API}/edits/${id}/tracks/production`, { track: "production", releases: [{ versionCodes: [code], status: "completed", releaseNotes: notesOf(a2) }] });
  await edit.commit(id);
  console.log(`versionCode ${code} sent to production (Google reviews it, then it goes live by itself)`);
} else {
  die("commands: tracks | next-code [step] | upload <aab> <track> [notes] | promote <code|latest> [notes]");
}
