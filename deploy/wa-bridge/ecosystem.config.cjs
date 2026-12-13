// pm2: one process, restarted if it dies or grows past RSS_RESTART_MB (default 700); the secret comes from /opt/wa-bridge/.env (ENV_FILE).
// HEAP_MB / RSS_RESTART_MB in that .env size the process to its machine: the defaults fit the 1 GB E2.1.Micro, a bigger VM
// (A1.Flex, 12 GB, 2026-12-13) sets more so many numbers don't hit the restart. A changed value needs `pm2 delete wa-bridge` +
// `wa-bridge-update` (startOrReload keeps the old node_args).
const fs = require('fs');
const ENV_FILE = '/opt/wa-bridge/.env';
const setting = (name, d) => {
  try { const m = new RegExp('^\\s*' + name + '\\s*=\\s*(\\d+)\\s*$', 'm').exec(fs.readFileSync(ENV_FILE, 'utf8')); return m ? parseInt(m[1], 10) : d; }
  catch { return d; }
};
const HEAP_MB = setting('HEAP_MB', 512), RSS_RESTART_MB = setting('RSS_RESTART_MB', 700);
module.exports = {
  apps: [{
    name: 'wa-bridge',
    script: 'src/main.mjs',
    cwd: __dirname,
    node_args: '--max-old-space-size=' + HEAP_MB,
    env: { NODE_ENV: 'production', ENV_FILE },
    max_memory_restart: RSS_RESTART_MB + 'M',
    kill_timeout: 8000,            // time to close every connection cleanly (the logins stay)
    exp_backoff_restart_delay: 2000,
    time: false,                   // our own lines carry the time already
  }],
};
