// Test pilotem na Chromium 38. Użycie: ATOM=/ścieżka/do/atom-shell-0.19/atom xvfb-run -a node test/run.js
const http = require('http');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { spawn, execFileSync } = require('child_process');
const old = require('../babel');

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const get = (port) => new Promise((resolve, reject) => {
  http.get({ port, path: '/json' }, (res) => {
    const parts = [];
    res.on('data', (d) => parts.push(d));
    res.on('end', () => resolve(Buffer.concat(parts)));
  }).on('error', reject);
});

async function connect() {
  for (let i = 0; i < 100; i++) {
    try {
      const target = JSON.parse(await get(9222)).find((t) => t.url.startsWith('file:'));
      if (target) {
        const socket = new WebSocket(target.webSocketDebuggerUrl);
        await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
        return socket;
      }
    } catch (e) { /* jeszcze się uruchamia */ }
    await sleep(200);
  }
  throw new Error('brak okna do testu');
}

(async () => {
  const video = '/tmp/kinora-mock.webm';
  if (!fs.existsSync(video)) execFileSync('ffmpeg', ['-loglevel', 'error', '-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=24', '-t', '600', '-c:v', 'libvpx', '-deadline', 'realtime', '-cpu-used', '8', '-g', '48', video]);
  const mock = await require('../../tizen/test/mock').start(8097, video);
  const shots = path.resolve(process.env.SHOTS || 'screens');
  fs.mkdirSync(shots, { recursive: true });
  const dist = path.resolve(__dirname, '..', 'dist');
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'kinora-lg-'));
  const atom = spawn(process.env.ATOM, [path.join(__dirname, 'app'), '--no-sandbox', '--disable-gpu', '--user-data-dir=' + profile], {
    stdio: process.env.ATOM_LOG ? 'inherit' : 'ignore', env: Object.assign({}, process.env, { HOME: profile, LANG: 'pl_PL.UTF-8', LANGUAGE: 'pl', APP_INDEX: path.join(dist, 'index.html') }),
  });
  try {
    const socket = await connect();
    const waiting = new Map();
    let id = 0;
    socket.onmessage = (m) => { const data = JSON.parse(m.data); if (waiting.has(data.id)) waiting.get(data.id)(data); };
    const run = async (code) => {
      const reply = await new Promise((resolve) => {
        waiting.set(++id, resolve);
        socket.send(JSON.stringify({ id, method: 'Runtime.evaluate', params: { expression: old(code), returnByValue: true } }));
      });
      if (reply.error || reply.result.wasThrown) throw new Error(JSON.stringify(reply.error || reply.result.result));
      return reply.result.result.value;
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
      // capturePage tej wersji wywraca się bez GPU, więc zrzut bierzemy z wirtualnego ekranu.
      async screenshot({ path: file }) { execFileSync('ffmpeg', ['-loglevel', 'error', '-y', '-f', 'x11grab', '-video_size', '1920x1080', '-i', process.env.DISPLAY, '-frames:v', '1', file]); },
    };
    console.log(await run('navigator.userAgent'));
    await run('window.errors = []; window.PalmSystem = {}; window.addEventListener("error", function (e) { window.errors.push(e.message); }); 1');
    await require('../../tizen/test/flow')(page, { server: '127.0.0.1:8097', shots, mock });
    const errors = await run('window.errors');
    if (errors.length) throw new Error(errors.join('; '));
    console.log('OK (Chromium 38)');
    socket.close();
  } finally {
    atom.kill('SIGKILL');
    mock.server.close();
  }
})().catch((e) => { console.error(e); process.exit(1); });
