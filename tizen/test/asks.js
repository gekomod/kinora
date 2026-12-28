// Prośby o filmy, sterowane samym pilotem. Użycie: node tizen/test/asks.js (NODE_PATH z playwright, CHANNEL, SHOTS, APP_INDEX jak w e2e.js).
const assert = require('node:assert');
const path = require('path');
const { chromium } = require('playwright');

(async () => {
  const mock = await require('./mock').start(8098, __filename);
  const browser = await chromium.launch({ channel: process.env.CHANNEL || undefined, args: ['--allow-file-access-from-files'] });
  const page = await browser.newPage({ viewport: { width: 1920, height: 1080 }, locale: 'pl-PL' }), errors = [];
  page.setDefaultTimeout(10000);
  page.on('pageerror', (e) => errors.push(e.message));
  const focus = () => page.evaluate(() => (Nav.current && document.body.contains(Nav.current) && (Nav.current.getAttribute('data-key') || Nav.current.textContent || Nav.current.tagName)) || null);
  const until = (f, a) => page.waitForFunction(f, a);
  const type = (term) => page.evaluate((t) => { const i = document.querySelector('input.search'); Nav.focus(i); i.value = t; i.submit(); }, term);
  const label = (text) => until((t) => ((document.querySelector('[data-key=ask-m77] em') || {}).textContent || '') === t, text);

  await page.goto('file://' + path.resolve(process.env.APP_INDEX || path.join(__dirname, '..', 'index.html')));
  await page.evaluate(() => new Jellyfin('http://127.0.0.1:8098').login('test', 'test1234').then((p) => { saveProfile(p); enter(p); }));
  await page.waitForSelector('.hero');

  // Zwykły Jellyfin: szukanie działa jak dotąd, bez próśb i bez błędu.
  await page.evaluate(() => tab('search'));
  await type('film');
  await page.waitForSelector('.grid [data-key=m0]');
  await page.waitForTimeout(300);
  assert.strictEqual(await page.textContent('.asks'), '');

  mock.trouble.asking = true;
  await type('film');
  await label('Poproś');
  if (process.env.SHOTS) await page.screenshot({ path: path.join(process.env.SHOTS, 'prosby.png') });
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('ArrowDown');
  assert.strictEqual(await focus(), 'ask-m77', 'pilot dochodzi do próśb');
  await page.keyboard.press('Enter');
  await page.waitForSelector('.dialog');
  assert.strictEqual(await focus(), 'Anuluj', 'przypadkowe OK niczego nie wysyła');
  await page.keyboard.press('ArrowLeft');
  await page.keyboard.press('Enter');
  await label('Czeka na zgodę');
  assert.strictEqual(await focus(), 'ask-m77', 'fokus wraca na ten sam kafel');

  // Własne prośby przy pustym polu; po wycofaniu ostatniej fokus nie ginie.
  await type('');
  await until(() => /Twoje prośby/.test(document.querySelector('.asks').textContent));
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  await page.waitForSelector('.dialog');
  await page.keyboard.press('ArrowLeft');
  await page.keyboard.press('Enter');
  await until(() => !document.querySelector('.asks').textContent);
  assert.ok(await focus(), 'fokus jest na ekranie');

  // Odmowa serwera: zrozumiały komunikat zamiast ciszy.
  mock.trouble.asking = 'full';
  await type('film');
  await label('Poproś');
  await page.evaluate(() => { Nav.focus(document.querySelector('[data-key=ask-m77]')); });
  await page.keyboard.press('Enter');
  await page.waitForSelector('.dialog');
  await page.keyboard.press('ArrowLeft');
  await page.keyboard.press('Enter');
  await until(() => /10 próśb/.test((document.querySelector('.dialog') || {}).textContent));
  assert.deepStrictEqual(errors, []);
  console.log('OK prośby');
  await browser.close();
  mock.server.close();
})().then(() => process.exit(0), (e) => { console.error(e); process.exit(1); });
