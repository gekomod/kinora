// Samodzielna aktualizacja na Samsungu, a z TV=lg na LG: paczka z package.sh (LG: z webos/build.js), udawane wydania i prawdziwa przeglądarka.
const assert = require('assert');
const crypto = require('crypto');
const fs = require('fs');
const http = require('http');
const os = require('os');
const path = require('path');
const { execFileSync } = require('child_process');
const { pathToFileURL } = require('url');
const { chromium } = require('playwright');

// PART=start albo PART=app uruchamia połowę testu, więc obie mogą iść równocześnie.
const lg = process.env.TV === 'lg';
const part = process.env.PART || '', port = (part === 'app' ? 8094 : 8095) - (lg ? 2 : 0), mockPort = lg ? 8098 : 8097, home = 'http://127.0.0.1:' + port;

(async () => {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'kinora-'));
  const tizen = path.join(__dirname, '..');
  const unix = (p) => p.replace(/\\/g, '/');
  const webos = path.join(tizen, '..', 'webos'), code = path.join(dir, 'code'), asset = lg ? 'Kinora-LG.json' : 'Kinora-Samsung.json';
  if (lg) execFileSync(process.execPath, [path.join(webos, 'build.js'), code]);
  // Tizen: wpis allow-navigation w config.xml włącza ochronę CSP. Bez własnej reguły obowiązuje ta domyślna i kod wstawiony wprost nie rusza.
  const DEFAULT_CSP = "default-src *; script-src 'self'; style-src 'self'; object-src 'none'";
  const protect = (app, rule) => {
    const index = path.join(app, 'index.html'), html = fs.readFileSync(index, 'utf8');
    // unsafe-eval tylko dla Playwrighta (waitForFunction).
    fs.writeFileSync(index, html.replace('<head>', '<head><meta http-equiv="Content-Security-Policy" content="' + rule.replace(/script-src/, "script-src 'unsafe-eval'") + '">'));
  };
  const pack = (version, rule) => {
    const wgt = path.join(dir, 'k.wgt'), app = path.join(dir, 'app');
    if (lg) execFileSync(process.execPath, [path.join(webos, 'build.js'), app, version, 'updates'], { env: { ...process.env, UPDATE_URL: home + '/latest', UPDATE_MIRROR: home + '/lg/' } });
    else {
    execFileSync('bash', [unix(path.join(tizen, 'package.sh')), version, unix(wgt)], { env: { ...process.env, UPDATE_URL: home + '/latest', UPDATE_PREFIX: home + '/' } });
    fs.rmSync(app, { recursive: true, force: true });
    execFileSync('python3', ['-c', 'import sys, zipfile; zipfile.ZipFile(sys.argv[1]).extractall(sys.argv[2])', wgt, app]);
    }
    const index = path.join(app, 'index.html'), config = path.join(app, 'config.js');
    fs.writeFileSync(config, fs.readFileSync(config, 'utf8').replace('window.BOOT = {', '$& "healthyAfter": 2500,'));
    if (!lg) {
      const xml = fs.readFileSync(path.join(app, 'config.xml'), 'utf8'), own = /<tizen:content-security-policy>([^<]+)</.exec(xml);
      if (rule || own || xml.includes('<tizen:allow-navigation>')) protect(app, rule || (own ? own[1] : DEFAULT_CSP));
    }
    return pathToFileURL(index).href;
  };

  let release = null;
  const publish = (version, change = () => {}, more = {}) => {
    const file = path.join(dir, 'b.json');
    execFileSync(process.execPath, [path.join(tizen, 'bundle.js'), '0.1.' + version, file, ...(lg ? [code] : [])]);
    const bundle = JSON.parse(fs.readFileSync(file, 'utf8'));
    change(bundle);
    const body = Buffer.from(JSON.stringify(bundle));
    release = { body, version, downloads: 0, info: { tag_name: 'v0.1.' + version, assets: [{ name: 'inny.wgt' }, { name: asset, browser_download_url: home + '/code', digest: 'sha256:' + crypto.createHash('sha256').update(body).digest('hex'), ...more }] } };
  };
  const server = http.createServer((req, res) => {
    // Jak na GitHubie: plik wydania nie ma CORS, więc LG bierze kod z gałęzi lg-kod.
    if (!lg || req.url !== '/code') res.setHeader('Access-Control-Allow-Origin', '*');
    if (!release) { res.statusCode = 500; return res.end(); }
    if (req.url === (lg ? '/lg/' + release.version + '.json' : '/code')) { release.downloads++; return res.end(release.body); }
    res.end(JSON.stringify(release.info));
  }).listen(port);

  const browser = await chromium.launch({ channel: process.env.CHANNEL || undefined, args: ['--autoplay-policy=no-user-gesture-required', '--allow-file-access-from-files', '--mute-audio'] });
  const page = await browser.newPage({ viewport: { width: 1920, height: 1080 }, locale: 'pl-PL' });
  let url = pack('0.1.100');
  const start = () => page.goto(url);
  const version = () => page.evaluate(() => window.APP_VERSION);
  const status = (wanted) => page.waitForFunction((w) => window.Boot && Boot.status === w, wanted, { timeout: 15000 });
  const healthy = () => page.waitForFunction(() => window.Boot && Boot.healthy, null, { timeout: 15000 });
  const codes = () => page.evaluate(() => Object.keys(localStorage).filter((k) => k.startsWith('kinora.boot.code.')).map((k) => +k.split('.').pop()).sort());

  if (part !== 'app') {
  // Bez internetu działa kod z paczki.
  await start();
  await page.waitForSelector('#app .screen');
  assert.strictEqual(await version(), '0.1.100');
  await status('failed');
  // Nowe wydanie: pobiera się samo, rusza przy następnym starcie i zostaje.
  publish(101, (b) => { b.js[b.js.length - 1].text += '\nwindow.MARK = "zażółć 101";'; b.css += '\nbody { outline: 1px solid rgb(1, 2, 3); }'; });
  await start();
  await status('ready');
  assert.strictEqual(await version(), '0.1.100', 'bieżąca sesja bez zmian');
  await start();
  assert.strictEqual(await version(), '0.1.101');
  assert.strictEqual(await page.evaluate(() => window.MARK), 'zażółć 101', 'polskie znaki całe');
  assert.strictEqual(await page.evaluate(() => getComputedStyle(document.body).outlineColor), 'rgb(1, 2, 3)', 'styl z wydania');
  await healthy();
  await status('current');
  assert.strictEqual(release.downloads, 1, 'pobrane raz');
  release = null;
  await start();
  assert.strictEqual(await version(), '0.1.101', 'zostaje także bez internetu');
  // Wydanie z błędem przy starcie: od razu wraca poprzednie i nie jest pobierane w kółko.
  publish(102, (b) => { b.js.find((f) => f.name === 'i18n.js').text = 'throw new Error("zepsute");'; });
  await start();
  await status('ready');
  await start();
  await page.waitForFunction(() => window.APP_VERSION === '0.1.101' && document.querySelector('#app .screen'), null, { timeout: 15000 });
  await status('rejected');
  assert.strictEqual(release.downloads, 1);
  await page.evaluate(() => Boot.check(true));
  await status('ready');
  assert.strictEqual(release.downloads, 2, 'ręcznie można spróbować jeszcze raz');
  await start();
  await page.waitForFunction(() => window.APP_VERSION === '0.1.101' && document.querySelector('#app .screen'), null, { timeout: 15000 });
  assert.deepStrictEqual(await codes(), [101], 'zepsuty kod usunięty');
  // Wydanie, które nic nie rysuje, choć nie zgłasza błędu.
  publish(103, (b) => { b.js = [{ name: 'pusty.js', text: 'window.EMPTY = 1;' }]; });
  await start();
  await status('ready');
  await start();
  await page.waitForFunction(() => window.APP_VERSION === '0.1.101' && document.querySelector('#app .screen'), null, { timeout: 15000 });
  // Zawieszone przy starcie: po dwóch nieudanych próbach nie rusza trzeci raz.
  publish(104);
  await start();
  await status('ready');
  for (const expected of ['0.1.104', '0.1.104', '0.1.101']) { await start(); assert.strictEqual(await version(), expected); }
  // Podmieniony plik, obcy adres i kod wymagający nowej paczki nie są używane.
  publish(105, undefined, { digest: 'sha256:' + '0'.repeat(64) });
  await start();
  await status('failed');
  publish(106, undefined, { browser_download_url: 'http://localhost:' + port + '/code' });
  if (!lg) {
  await start();
  await status('failed');
  assert.strictEqual(release.downloads, 0, 'z obcego adresu nic nie pobiera');
  }
  publish(107, (b) => { b.shell = 99; });
  await start();
  await status('package');
  assert.deepStrictEqual(await codes(), [101]);
  // Sprawdzony kod, który przestał rysować ekran, ustępuje temu z paczki.
  await page.evaluate(() => { const key = 'kinora.boot.code.101', code = JSON.parse(localStorage.getItem(key)); code.js = [{ name: 'pusty.js', text: '' }]; localStorage.setItem(key, JSON.stringify(code)); });
  await start();
  await page.waitForFunction(() => window.APP_VERSION === '0.1.100' && document.querySelector('#app .screen'), null, { timeout: 15000 });
  assert.deepStrictEqual(await codes(), []);
  if (!lg) {
    // Telewizor blokuje kod wstawiony wprost: działa kod z paczki, nic się nie pobiera, a Ustawienia proszą o instalację.
    publish(109);
    await start();
    await status('ready');
    url = pack('0.1.100', DEFAULT_CSP);
    await start();
    await page.waitForSelector('#app .screen');
    assert.strictEqual(await version(), '0.1.100');
    await status('package');
    assert.strictEqual(release.downloads, 1);
    assert.deepStrictEqual(await codes(), []);
    url = pack('0.1.100');
  }
  }
  if (part !== 'start') {
  // Cała aplikacja działa z pobranego kodu, a aktualizację widać w Ustawieniach.
  publish(108);
  await start();
  await status('ready');
  await start();
  await healthy();
  assert.strictEqual(await version(), '0.1.108');
  assert.deepStrictEqual(await codes(), [108], 'stary kod usunięty');
  const video = process.env.VIDEO || path.join(os.tmpdir(), 'kinora-mock.mp4');
  if (!fs.existsSync(video)) execFileSync('ffmpeg', ['-loglevel', 'error', '-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=24', '-t', '600', '-c:v', 'libx264', '-preset', 'ultrafast', '-pix_fmt', 'yuv420p', '-g', '48', '-movflags', '+faststart', video]);
  const shots = path.resolve(process.env.SHOTS || 'screens-update');
  fs.mkdirSync(shots, { recursive: true });
  const mock = await require('./mock').start(mockPort, video);
  await require('./flow')(page, { server: '127.0.0.1:' + mockPort, shots, mock });
  // Ręczna instalacja nowszej paczki wygrywa z pobranym kodem.
  url = pack('0.1.200');
  await start();
  assert.strictEqual(await version(), '0.1.200');
  assert.deepStrictEqual(await codes(), []);
  mock.server.close();
  }
  console.log('OK');
  await browser.close();
  server.close();
  fs.rmSync(dir, { recursive: true, force: true });
})().catch((e) => { console.error(e); process.exit(1); });
