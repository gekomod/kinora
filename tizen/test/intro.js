// „Pomiń czołówkę” sterowane pilotem. Użycie: node tizen/test/intro.js <film.mp4, co najmniej 40 s> (NODE_PATH, CHANNEL, SHOTS, APP_INDEX jak w e2e.js).
const assert = require('node:assert');
const path = require('path');
const { chromium } = require('playwright');

(async () => {
  const mock = await require('./mock').start(8093, path.resolve(process.argv[2]));
  mock.trouble.intro = true;
  const browser = await chromium.launch({ channel: process.env.CHANNEL || undefined, args: ['--autoplay-policy=no-user-gesture-required', '--allow-file-access-from-files', '--mute-audio'] });
  const page = await browser.newPage({ viewport: { width: 1920, height: 1080 }, locale: 'pl-PL' }), errors = [];
  page.setDefaultTimeout(20000);
  page.on('pageerror', (e) => errors.push(e.message));
  const until = (f) => page.waitForFunction(f);
  const watch = (id) => page.evaluate((i) => open('player', { id: i, fromStart: true }), id);
  const skipped = () => until(() => { const v = document.querySelector('video'); return v.currentTime >= 20 && !v.paused && document.querySelector('.skip').classList.contains('hidden'); });

  await page.goto('file://' + path.resolve(process.env.APP_INDEX || path.join(__dirname, '..', 'index.html')));
  await page.evaluate(() => new Jellyfin('http://127.0.0.1:8093').login('test', 'test1234').then((p) => { saveProfile(p); enter(p); }));
  await page.waitForSelector('.hero');

  // Pasek jest na ekranie: przycisk sam dostaje fokus.
  await watch('e1');
  await until(() => Nav.current && Nav.current.classList.contains('skip'));
  if (process.env.SHOTS) await page.screenshot({ path: path.join(process.env.SHOTS, 'czolowka.png') });
  await page.keyboard.press('Enter');
  await skipped();
  await page.evaluate(() => back());

  // Pasek już zniknął: OK pomija czołówkę zamiast zatrzymać film, a strzałka w dół dalej pokazuje sterowanie.
  await watch('e1');
  await until(() => !document.querySelector('.skip').classList.contains('hidden') && document.querySelector('.osd').classList.contains('hidden'));
  await page.keyboard.press('Enter');
  await skipped();
  await page.keyboard.press('Enter');
  await until(() => document.querySelector('video').paused);
  await page.evaluate(() => back());

  // Odcinek bez czołówki: OK jak zawsze zatrzymuje.
  await watch('e2');
  await until(() => document.querySelector('video') && document.querySelector('video').currentTime > 1.5);
  assert.ok(await page.evaluate(() => document.querySelector('.skip').classList.contains('hidden')));
  await page.keyboard.press('Enter');
  await until(() => document.querySelector('video').paused);
  assert.deepStrictEqual(errors, []);
  console.log('OK czołówka');
  await browser.close();
  mock.server.close();
})().then(() => process.exit(0), (e) => { console.error(e); process.exit(1); });
