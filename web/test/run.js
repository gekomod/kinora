// Przejście przez Kinorę w przeglądarce z udawanym serwerem: komputer i telefon.
// Użycie: node web/build.js && node web/test/run.js <film.mp4> [port]; ENGINE=webkit sprawdza silnik Safari, CHANNEL=chrome wybiera przeglądarkę.
// HLS=<katalog z main.m3u8> sprawdza też film przerobiony przez serwer; HLS_NATIVE=1 wymaga, by przeglądarka zagrała go sama.
const assert = require('node:assert');
const fs = require('fs');
const http = require('http');
const path = require('path');
const playwright = require('playwright');
const mock = require('../../tizen/test/mock.js');

const dist = path.join(__dirname, '..', 'dist');
const engine = process.env.ENGINE || 'chromium', port = +(process.argv[3] || 8097), origin = 'http://127.0.0.1:' + port;
const hlsUrl = `http://127.0.0.1:${port + 1}/main.m3u8?ApiKey=x`;
const TYPES = { '.js': 'text/javascript', '.css': 'text/css', '.png': 'image/png', '.html': 'text/html', '.webmanifest': 'application/manifest+json' };
const sizes = {
  komputer: { viewport: { width: 1440, height: 810 } },
  telefon: { viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true }
};

async function walk(browser, name, options) {
  const context = await browser.newContext({ ...options, locale: 'pl-PL' });
  const page = await context.newPage(), errors = [], phone = !!options.hasTouch;
  page.setDefaultTimeout(15000);
  page.on('pageerror', (e) => errors.push(e.message));
  await page.route(origin + '/app**', (r) => r.fulfill({ contentType: 'text/html', body: fs.readFileSync(path.join(dist, 'index.html')) }));
  await page.route(origin + '/app/**', (r) => {
    const file = path.basename(new URL(r.request().url()).pathname);
    return r.fulfill({ contentType: TYPES[path.extname(file)], body: fs.readFileSync(path.join(dist, file)) });
  });
  const press = (s) => phone ? page.tap(s) : page.click(s);
  const fits = async (where) => assert.ok(await page.evaluate(() => { const m = document.querySelector('main') || document.body; return m.scrollWidth <= m.clientWidth + 1; }), where + ' wystaje w bok');
  const paused = () => page.evaluate(() => document.querySelector('video').paused);
  const hidden = () => page.evaluate(() => document.querySelector('.osd').classList.contains('hidden'));

  // Adres serwera jest znany: od razu nazwa i hasło, bez „Zmień serwer”.
  await page.goto(origin + '/app');
  await page.waitForSelector('input[type=password]');
  assert.ok(!(await page.textContent('#app')).includes('Zmień serwer'));
  await page.fill('input[type=text]', 'test');
  await page.fill('input[type=password]', 'test1234');
  await press('.btn.primary');
  await page.waitForSelector('.person');
  await press('.person');
  await page.waitForSelector('.hero');
  await fits('start');

  // „Wstecz” przeglądarki wraca o jeden ekran i nie wychodzi ze strony.
  await page.evaluate(() => open('detail', { id: 'm1' }));
  await page.waitForSelector('[data-key=play]');
  await fits('karta filmu');
  await page.goBack();
  await page.waitForSelector('[data-key=hero]');
  assert.strictEqual(await page.evaluate(() => App.stack.length), 1);

  await page.evaluate(() => open('detail', { id: 'm1' }));
  await press('[data-key=play]');
  await page.waitForFunction(() => { const v = document.querySelector('video'); return v && v.currentTime > 0.5 && !v.paused; }).catch(async (e) => {
    console.error('film nie gra:', await page.evaluate(() => {
      const v = document.querySelector('video'), t = document.createElement('video');
      return JSON.stringify({ src: v && v.currentSrc.replace(/ApiKey=[^&]*/i, ''), error: v && v.error && v.error.code + ' ' + v.error.message, ready: v && v.readyState, network: v && v.networkState, paused: v && v.paused, time: v && v.currentTime,
        h264: t.canPlayType('video/mp4; codecs="avc1.64001f"'), aac: t.canPlayType('audio/mp4; codecs="mp4a.40.2"'), ekran: (document.querySelector('.player') || document.body).innerText.slice(0, 200) });
    }), errors);
    throw e;
  });
  await page.evaluate(() => { document.querySelector('video').loop = true; });
  if (phone) {
    // Dotknięcie pokazuje i chowa sterowanie, filmu nie zatrzymuje.
    await page.waitForFunction(() => document.querySelector('.osd').classList.contains('hidden'));
    await page.touchscreen.tap(200, 250);
    assert.strictEqual(await hidden(), false);
    await page.waitForTimeout(400);
    await page.touchscreen.tap(200, 250);
    assert.strictEqual(await hidden(), true);
    assert.strictEqual(await paused(), false);
    await page.waitForTimeout(400);
    await page.touchscreen.tap(200, 250);
    const bar = await page.locator('.bar .track').boundingBox();
    await page.touchscreen.tap(bar.x + bar.width / 2, bar.y + bar.height / 2);
    await page.waitForFunction(() => { const v = document.querySelector('video'); return v.currentTime > v.duration * 0.4; });
  } else {
    await page.mouse.click(700, 250);
    assert.strictEqual(await paused(), true);
    await page.keyboard.press(' ');
    await page.waitForFunction(() => !document.querySelector('video').paused);
  }
  await page.goBack();
  await page.waitForSelector('[data-key=play]');
  assert.strictEqual(await page.evaluate(() => document.querySelectorAll('video').length), 0);

  // Odmowa odtwarzania bez dotknięcia: film czeka na „Odtwarzaj”.
  await page.evaluate(() => {
    const real = HTMLMediaElement.prototype.play;
    HTMLMediaElement.prototype.play = function () { HTMLMediaElement.prototype.play = real; return Promise.reject(new DOMException('', 'NotAllowedError')); };
    open('player', { id: 'm1' });
  });
  await page.waitForFunction(() => /Odtwarzaj/.test((document.querySelector('.osd .primary') || {}).textContent));
  await press('.osd .primary');
  await page.waitForFunction(() => !document.querySelector('video').paused);
  await page.goBack();

  // Dźwięk, którego przeglądarki nie grają, zawsze idzie przez serwer. Same milczą, bez błędu.
  assert.deepStrictEqual(await page.evaluate(() => [WEB.hears('aac'), WEB.hears('dts'), WEB.hears('truehd'), WEB.sees({ Codec: 'h264' }, 'mp4'), WEB.sees({ Codec: 'h264', BitDepth: 10 }, 'mp4'), WEB.sees({ Codec: 'mpeg4' }, 'avi'), WEB.copies({ Codec: 'h264', BitDepth: 8 }), WEB.copies({ Codec: 'hevc' })]),
    [true, false, false, true, false, false, true, false]);

  // Film przerobiony przez serwer (HLS): Safari gra go samo, pozostałe przez hls.js. Start od środka, jak przy wznawianiu.
  if (process.env.HLS) {
    const how = await page.evaluate((url) => new Promise((done) => {
      const v = WEB.video(), native = !!v.canPlayType('application/vnd.apple.mpegurl');
      if (!native && !Hls.isSupported()) return done('brak HLS');
      const wait = setTimeout(() => done('HLS nie gra: ' + v.currentTime + ' ' + v.readyState), 12000);
      const over = (text) => { clearTimeout(wait); WEB.detach(); v.removeAttribute('src'); v.load(); v.remove(); done(text); };
      document.body.appendChild(v);
      v.addEventListener('loadedmetadata', () => { if (Math.abs(v.currentTime - 30) > 1) v.currentTime = 30; WEB.play(v, () => over('HLS zablokowany')); });
      v.addEventListener('timeupdate', () => { if (v.currentTime > 31 && v.videoWidth) over((v.src.startsWith('blob:') ? 'hls.js' : 'wbudowany') + ' OK'); });
      WEB.attach(v, url, 30, () => over('HLS błąd ' + (v.error && v.error.message)));
    }), hlsUrl);
    console.log('HLS:', how);
    assert.match(how, process.env.HLS_NATIVE ? /^wbudowany OK/ : /OK$|^brak HLS$/);
  }

  for (const screen of ['library', 'favorites', 'search', 'settings']) {
    await page.evaluate((s) => tab(s), screen);
    await page.waitForSelector('main header');
    await page.waitForTimeout(200);
    await fits(screen);
  }
  await page.reload();
  await page.waitForSelector('.hero');
  assert.deepStrictEqual(errors, []);
  await context.close();
  console.log('OK', engine, name);
}

(async () => {
  const server = await mock.start(port, process.argv[2]);
  if (process.env.HLS) {
    const files = http.createServer((q, a) => {
      const file = path.join(process.env.HLS, path.basename(new URL(q.url, 'http://x').pathname));
      if (!fs.existsSync(file)) { a.statusCode = 404; return a.end(); }
      a.setHeader('Access-Control-Allow-Origin', '*');
      a.setHeader('Content-Type', file.endsWith('.ts') ? 'video/mp2t' : 'application/vnd.apple.mpegurl');
      a.end(fs.readFileSync(file));
    });
    await new Promise((done) => files.listen(port + 1, done));
  }
  const browser = await playwright[engine].launch(engine === 'chromium' ? { channel: process.env.CHANNEL, args: ['--mute-audio'] } : {});
  try { for (const [name, options] of Object.entries(sizes)) await walk(browser, name, options); } finally { await browser.close(); server.server.close(); }
})().then(() => process.exit(0), (e) => { console.error(e); process.exit(1); });
