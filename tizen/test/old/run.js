// Ten sam test pilotem na Chromium 56. Użycie: ELECTRON=/ścieżka/do/electron-1.6 xvfb-run -a node test/old/run.js
const http = require('http');
const fs = require('fs');
const path = require('path');
const { spawn, execFileSync } = require('child_process');

const call = (url, body) => new Promise((resolve, reject) => {
  const req = http.request({ port: 9223, path: url, method: 'POST' }, (res) => {
    const parts = [];
    res.on('data', (d) => parts.push(d));
    res.on('end', () => resolve(Buffer.concat(parts)));
  });
  req.on('error', reject);
  req.end(body);
});
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const run = async (code) => {
  const out = JSON.parse(await call('/eval', code));
  if (out.error) throw new Error(out.error);
  return out.value;
};
const page = {
  on() {},
  evaluate: (fn, arg) => run('(' + fn + ')(' + JSON.stringify(arg === undefined ? null : arg) + ')'),
  waitForTimeout: sleep,
  keyboard: { type: (text) => page.evaluate((t) => { document.activeElement.value += t; }, text) },
  $: (selector) => page.evaluate((s) => (document.querySelector(s) ? true : null), selector),
  async waitForFunction(fn, arg, options) {
    const end = Date.now() + ((options && options.timeout) || 30000);
    while (!(await page.evaluate(fn, arg))) {
      if (Date.now() > end) throw new Error('Nie doczekaliśmy się: ' + fn);
      await sleep(200);
    }
  },
  waitForSelector: (selector, options) => page.waitForFunction((s) => {
    const e = document.querySelector(s[0]);
    return !!e && (s[1] || e.getClientRects().length > 0);
  }, [selector, options && options.state === 'attached'], options),
  async screenshot({ path: file }) { fs.writeFileSync(file, await call('/shot')); },
};

(async () => {
  let server = process.env.JELLYFIN, mock = null;
  if (!server) {
    // Stary Chromium z Electrona nie ma H.264, więc tu film w VP8.
    const video = '/tmp/kinora-mock.webm';
    if (!fs.existsSync(video)) execFileSync('ffmpeg', ['-loglevel', 'error', '-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=24', '-t', '600', '-c:v', 'libvpx', '-deadline', 'realtime', '-cpu-used', '8', '-g', '48', video]);
    mock = await require('../mock').start(8097, video);
    server = '127.0.0.1:8097';
  }
  const shots = path.resolve(process.env.SHOTS || 'screens-old');
  fs.mkdirSync(shots, { recursive: true });
  const electron = spawn(process.env.ELECTRON, ['--no-sandbox', '--disable-gpu', path.join(__dirname, 'main.js')], {
    stdio: 'ignore', env: Object.assign({}, process.env, { LANG: 'pl_PL.UTF-8', LANGUAGE: 'pl', APP_INDEX: path.resolve(__dirname, '..', '..', 'index.html') }),
  });
  try {
    for (let i = 0; ; i++) {
      try { await run('1'); break; } catch (e) { if (i > 100) throw e; await sleep(200); }
    }
    console.log(await run('navigator.userAgent'));
    await run('window.errors = []; window.addEventListener("error", function (e) { window.errors.push(e.message); }); 1');
    await require('../flow')(page, { server, shots, mock });
    const errors = await run('window.errors');
    if (errors.length) throw new Error(errors.join('; '));
    console.log('OK (Chromium 56)');
  } finally {
    electron.kill();
    if (mock) mock.server.close();
  }
})().catch((e) => { console.error(e); process.exit(1); });
