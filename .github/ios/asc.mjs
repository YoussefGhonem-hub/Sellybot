// App Store Connect API for the iPhone app's TestFlight pipeline (.github/workflows/ios-testflight.yml, docs: .github/IOS-TESTFLIGHT.md).
// Node 18+, no packages. It never prints the key, the token, the .p12 or a password.
//
// The API key comes from the environment:
//   ASC_KEY_ID, ASC_ISSUER_ID, and ASC_KEY_PATH (a .p8 file) or ASC_KEY_P8 (its text).
//
// Commands:
//   node asc.mjs info                      the app, every certificate on the team, this app's profiles (nothing is changed)
//   node asc.mjs signing <dir>             a new Apple Distribution certificate + the App Store profile «Sellybot App Store CI»,
//                                          files in <dir> (needs openssl). Never revokes or deletes anything.
//   node asc.mjs profile <dir>             only a new profile for the newest certificate in <dir> (after the old profile expired)
//   node asc.mjs next-build [step]         the next build number: the highest App Store Connect has + step (default 1)
//   node asc.mjs wait <buildNumber> [min]  waits until Apple has processed that build (VALID); prints its id
//   node asc.mjs testers <buildId> [group] puts the build in the internal group (default «Team») and waits until it's ready to test
import crypto from "node:crypto"; import fs from "node:fs"; import path from "node:path"; import { execFileSync } from "node:child_process";

const APP_ID = process.env.ASC_APP_ID || "6840321578", BUNDLE = process.env.ASC_BUNDLE_ID || "online.sellybot.app", PROFILE_NAME = "Sellybot App Store CI";
const API = "https://api.appstoreconnect.apple.com";
const sleep = ms => new Promise(r => setTimeout(r, ms));
const die = m => { console.error("ERROR: " + m); process.exit(1); };

function token() {
  const kid = process.env.ASC_KEY_ID, iss = process.env.ASC_ISSUER_ID;
  const pem = process.env.ASC_KEY_P8 || (process.env.ASC_KEY_PATH && fs.readFileSync(process.env.ASC_KEY_PATH, "utf8"));
  if (!kid || !iss || !pem) die("ASC_KEY_ID, ASC_ISSUER_ID and ASC_KEY_PATH (or ASC_KEY_P8) are needed");
  const b64 = o => Buffer.from(JSON.stringify(o)).toString("base64url"), now = Math.floor(Date.now() / 1000);
  const data = b64({ alg: "ES256", kid, typ: "JWT" }) + "." + b64({ iss, iat: now, exp: now + 15 * 60, aud: "appstoreconnect-v1" });
  return data + "." + crypto.sign("sha256", Buffer.from(data), { key: pem, dsaEncoding: "ieee-p1363" }).toString("base64url");
}
let tk = null, tkAt = 0;
async function api(method, p, body) {
  if (!tk || Date.now() - tkAt > 10 * 60e3) { tk = token(); tkAt = Date.now(); }
  for (let i = 0; ; i++) {
    const r = await fetch(API + p, { method, headers: { Authorization: "Bearer " + tk, "Content-Type": "application/json" }, body: body ? JSON.stringify(body) : undefined });
    const t = await r.text(); let j = null; try { j = t ? JSON.parse(t) : null; } catch { }
    if ((r.status === 429 || r.status >= 500) && i < 4) { await sleep(3000 * (i + 1)); continue; }
    if (!r.ok) { const e = new Error(`${method} ${p.split("?")[0]} -> ${r.status} ${(j && j.errors || []).map(x => x.code + ": " + (x.detail || x.title)).join(" | ") || t.slice(0, 300)}`); e.status = r.status; e.body = j; throw e; }
    return j;
  }
}
const all = async p => { let out = [], next = p; while (next) { const j = await api("GET", next); out = out.concat(j.data || []); next = j.links && j.links.next ? j.links.next.replace(API, "") : null; } return out; };

async function bundleIdRes() {
  const l = await all(`/v1/bundleIds?filter[identifier]=${encodeURIComponent(BUNDLE)}&limit=200`);
  const b = l.find(x => x.attributes.identifier === BUNDLE); if (!b) die(`no bundle id ${BUNDLE} on the team`); return b;
}
const certLine = c => `${c.id}  ${c.attributes.certificateType}  "${c.attributes.name || c.attributes.displayName}"  expires ${String(c.attributes.expirationDate).slice(0, 10)}  serial …${String(c.attributes.serialNumber).slice(-6)}`;

async function info() {
  const app = await api("GET", `/v1/apps/${APP_ID}`); console.log(`app ${APP_ID}: "${app.data.attributes.name}" ${app.data.attributes.bundleId}`);
  const certs = await all(`/v1/certificates?limit=200`);
  console.log(`certificates on the team (${certs.length}):`); certs.forEach(c => console.log("  " + certLine(c)));
  const b = await bundleIdRes(); console.log(`bundle id ${BUNDLE}: ${b.id}`);
  const profs = await all(`/v1/bundleIds/${b.id}/profiles?limit=200`);
  console.log(`profiles for it (${profs.length}):`); profs.forEach(p => console.log(`  ${p.id}  ${p.attributes.profileType}  "${p.attributes.name}"  ${p.attributes.profileState}  expires ${String(p.attributes.expirationDate).slice(0, 10)}`));
  const groups = await all(`/v1/apps/${APP_ID}/betaGroups?limit=200`);
  console.log(`beta groups (${groups.length}):`); groups.forEach(g => console.log(`  ${g.id}  "${g.attributes.name}"  internal=${g.attributes.isInternalGroup}  allBuilds=${g.attributes.hasAccessToAllBuilds}`));
  const builds = await api("GET", `/v1/builds?filter[app]=${APP_ID}&sort=-uploadedDate&limit=5&fields[builds]=version,processingState,uploadedDate`);
  console.log(`latest builds (${builds.data.length}):`); builds.data.forEach(x => console.log(`  ${x.id}  build ${x.attributes.version}  ${x.attributes.processingState}  ${x.attributes.uploadedDate}`));
}

const ossl = (args, opt) => execFileSync("openssl", args, { stdio: ["ignore", "pipe", "pipe"], ...opt });
async function makeProfile(dir, certId) {
  const b = await bundleIdRes();
  // a profile name must be unique: an older one with the same name (expired or of a revoked certificate) gets a dated name
  const same = (await all(`/v1/bundleIds/${b.id}/profiles?limit=200`)).filter(p => p.attributes.name === PROFILE_NAME);
  const name = same.length ? `${PROFILE_NAME} ${new Date().toISOString().slice(0, 10)}` : PROFILE_NAME;
  const p = await api("POST", "/v1/profiles", { data: { type: "profiles", attributes: { name, profileType: "IOS_APP_STORE" },
    relationships: { bundleId: { data: { type: "bundleIds", id: b.id } }, certificates: { data: [{ type: "certificates", id: certId }] } } } });
  fs.writeFileSync(path.join(dir, "profile.mobileprovision"), Buffer.from(p.data.attributes.profileContent, "base64"));
  console.log(`profile ${p.data.id} "${p.data.attributes.name}" ${p.data.attributes.profileType}, expires ${String(p.data.attributes.expirationDate).slice(0, 10)} -> profile.mobileprovision`);
  return p.data;
}
async function signing(dir) {
  if (!dir) die("give a folder for the files"); fs.mkdirSync(dir, { recursive: true });
  for (const f of ["dist.key", "dist.p12"]) if (fs.existsSync(path.join(dir, f))) die(`${f} is already in ${dir}: move the old files away first (nothing was changed)`);
  const before = await all(`/v1/certificates?limit=200`), dist = before.filter(c => /DISTRIBUTION/.test(c.attributes.certificateType));
  console.log(`distribution certificates now (${dist.length}):`); dist.forEach(c => console.log("  " + certLine(c)));
  const key = path.join(dir, "dist.key"), csr = path.join(dir, "dist.csr");
  ossl(["genrsa", "-out", key, "2048"]);
  ossl(["req", "-new", "-key", key, "-out", csr, "-subj", "/CN=Sellybot CI/O=Sellybot/C=EG"]);
  let c;
  try { c = await api("POST", "/v1/certificates", { data: { type: "certificates", attributes: { certificateType: "DISTRIBUTION", csrContent: fs.readFileSync(csr, "utf8") } } }); }
  catch (e) {
    fs.rmSync(key, { force: true }); fs.rmSync(csr, { force: true });
    die(`Apple refused a new distribution certificate (${e.message}). Nothing was revoked. The ones above exist; if the limit is reached, the owner chooses one to revoke.`);
  }
  const cer = path.join(dir, "dist.cer"), pemC = path.join(dir, "dist.cert.pem");
  fs.writeFileSync(cer, Buffer.from(c.data.attributes.certificateContent, "base64"));
  ossl(["x509", "-inform", "DER", "-in", cer, "-out", pemC]);
  console.log(`certificate ${c.data.id} ${c.data.attributes.certificateType}, expires ${String(c.data.attributes.expirationDate).slice(0, 10)} -> dist.cer`);
  // the .p12 with algorithms macOS's `security import` reads (OpenSSL 3's AES default isn't)
  const pass = crypto.randomBytes(24).toString("base64url"), passF = path.join(dir, "p12-password.txt");
  fs.writeFileSync(passF, pass, { mode: 0o600 });
  ossl(["pkcs12", "-export", "-inkey", key, "-in", pemC, "-name", "Sellybot CI Apple Distribution", "-out", path.join(dir, "dist.p12"),
    "-passout", "file:" + passF, "-keypbe", "PBE-SHA1-3DES", "-certpbe", "PBE-SHA1-3DES", "-macalg", "sha1"]);
  console.log("dist.p12 + p12-password.txt written");
  fs.writeFileSync(path.join(dir, "certificate-id.txt"), c.data.id);
  await makeProfile(dir, c.data.id);
}
async function profileOnly(dir) {
  const id = fs.readFileSync(path.join(dir, "certificate-id.txt"), "utf8").trim(); await makeProfile(dir, id);
}

// the highest build number App Store Connect has, + <step> (the run's attempt: a re-run skips past a build its first attempt may have
// uploaded that isn't listed yet, so it never sends a number twice)
async function nextBuild(step) {
  const builds = await all(`/v1/builds?filter[app]=${APP_ID}&limit=200&fields[builds]=version`);
  const hi = builds.reduce((m, b) => Math.max(m, parseInt(b.attributes.version, 10) || 0), 0);
  console.log(hi + Math.max(1, parseInt(step || "1", 10) || 1));
}
async function findBuild(n) {
  const l = await api("GET", `/v1/builds?filter[app]=${APP_ID}&filter[version]=${encodeURIComponent(n)}&limit=5&fields[builds]=version,processingState,uploadedDate,usesNonExemptEncryption`);
  return (l.data || [])[0] || null;
}
async function wait(n, minutes) {
  const end = Date.now() + (parseInt(minutes || "45", 10)) * 60e3; let last = "";
  while (Date.now() < end) {
    const b = await findBuild(n), st = b ? b.attributes.processingState : "NOT_LISTED_YET";
    if (st !== last) { console.error(`${new Date().toISOString().slice(11, 19)} build ${n}: ${st}`); last = st; }
    if (st === "VALID") { console.log(b.id); return; }
    if (st === "INVALID" || st === "FAILED") die(`Apple marked build ${n} ${st}. App Store Connect sends the reason by email to the account holder.`);
    await sleep(30e3);
  }
  die(`build ${n} wasn't processed within ${minutes || 45} minutes (last state ${last})`);
}
async function testers(buildId, groupName) {
  groupName = groupName || "Team";
  const groups = await all(`/v1/apps/${APP_ID}/betaGroups?limit=200`), g = groups.find(x => x.attributes.name === groupName);
  if (!g) die(`no beta group "${groupName}" (groups: ${groups.map(x => x.attributes.name).join(", ")})`);
  const inIt = async () => (await all(`/v1/builds/${buildId}/betaGroups?limit=200`)).some(x => x.id === g.id);
  if (g.attributes.hasAccessToAllBuilds) console.error(`group "${groupName}" gets every build by itself`);
  else if (!(await inIt())) {
    await api("POST", `/v1/betaGroups/${g.id}/relationships/builds`, { data: [{ type: "builds", id: buildId }] });
    console.error(`added the build to "${groupName}"`);
  } else console.error(`the build is already in "${groupName}"`);
  // ready for internal testers: its beta details say so (a minute or two after processing)
  const end = Date.now() + 10 * 60e3; let st = "";
  while (Date.now() < end) {
    const d = await api("GET", `/v1/builds/${buildId}/buildBetaDetail`); st = d.data.attributes.internalBuildState;
    if (st === "IN_BETA_TESTING" || st === "READY_FOR_BETA_TESTING") break;
    if (st === "MISSING_EXPORT_COMPLIANCE") die("Apple is waiting for the export compliance answer (ITSAppUsesNonExemptEncryption wasn't in the build)");
    await sleep(20e3);
  }
  const ok = g.attributes.hasAccessToAllBuilds || await inIt();
  console.log(`group=${groupName} inGroup=${ok} internalState=${st}`);
  if (!ok || !(st === "IN_BETA_TESTING" || st === "READY_FOR_BETA_TESTING")) die("the build isn't ready for the group yet");
}

const [cmd, a, b] = process.argv.slice(2);
const run = { info, signing: () => signing(a), profile: () => profileOnly(a), "next-build": () => nextBuild(a), wait: () => wait(a, b), testers: () => testers(a, b) }[cmd];
if (!run) die("commands: info | signing <dir> | profile <dir> | next-build [floor] | wait <build> [minutes] | testers <buildId> [group]");
run().catch(e => die(e.message));
