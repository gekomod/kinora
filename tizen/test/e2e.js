// Cała aplikacja sterowana samym pilotem (klawiszami) w Chrome. JELLYFIN=adres prawdziwego serwera albo mock.
const { chromium } = require('playwright');
const assert = require('assert');
const path = require('path');
const fs = require('fs');
const { execFileSync } = require('child_process');

(async () => {
  let server = process.env.JELLYFIN, mock = null;
  if (!server) {
    const video = '/tmp/kinora-mock.mp4';
    if (!fs.existsSync(video)) execFileSync('ffmpeg', ['-loglevel', 'error', '-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=24', '-t', '600', '-c:v', 'libx264', '-preset', 'ultrafast', '-pix_fmt', 'yuv420p', '-g', '48', '-movflags', '+faststart', video]);
    mock = await require('./mock').start(8097, video);
    server = '127.0.0.1:8097';
  }
  const shots = path.resolve(process.env.SHOTS || 'screens');
  fs.mkdirSync(shots, { recursive: true });
  const browser = await chromium.launch({ channel: process.env.CHANNEL || undefined, args: ['--autoplay-policy=no-user-gesture-required', '--allow-file-access-from-files'] });
  const page = await browser.newPage({ viewport: { width: 1920, height: 1080 } });
  const errors = [];
  page.on('pageerror', (e) => errors.push(e.message));
  await page.goto('file://' + path.resolve(__dirname, '..', 'index.html'));

  let n = 0;
  const shot = async (name) => { await page.waitForTimeout(700); await page.screenshot({ path: path.join(shots, String(++n).padStart(2, '0') + '-' + name + '.png') }); };
  const key = async (code, times = 1) => {
    for (let i = 0; i < times; i++) {
      await page.evaluate((c) => (document.activeElement || document.body).dispatchEvent(new KeyboardEvent('keydown', { keyCode: c, bubbles: true, cancelable: true })), code);
      await page.waitForTimeout(150);
    }
  };
  const [LEFT, UP, RIGHT, DOWN, OK, BACK] = [37, 38, 39, 40, 13, 10009];
  const focused = () => page.evaluate(() => { const e = document.querySelector('.f.focus'); return e ? (e.getAttribute('data-key') || e.textContent || e.placeholder).trim() : ''; });
  const see = (selector) => page.waitForSelector(selector, { timeout: 30000 });
  // Przechodzi klawiszami do elementu o danym tekście.
  const goTo = async (text, dir, limit = 12) => {
    for (let i = 0; i <= limit; i++) {
      if ((await focused()).includes(text)) return;
      await key(dir);
    }
    await shot('blad');
    throw new Error('Nie dojechaliśmy do: ' + text + ', fokus: ' + (await focused()));
  };

  await see('input');
  await shot('serwer');
  await page.keyboard.type(server);
  await key(OK);
  await see('input[type=password]');
  await page.keyboard.type('test');
  await key(OK);
  await page.keyboard.type('test1234');
  await shot('logowanie');
  await key(OK);
  await see('.who');
  await shot('profile');
  await key(OK);
  await see('.hero .btn');
  await see('.row .card');
  assert.strictEqual(await focused(), 'hero', 'fokus zaczyna na „Oglądaj teraz”');
  await shot('start');
  await key(DOWN);
  assert.ok((await focused()).startsWith('view-'), 'w dół: kafle bibliotek, jest ' + (await focused()));
  await key(DOWN);
  await shot('start-rzad');
  await key(RIGHT);
  await key(OK);
  await page.waitForSelector('.player, .detail .hero', { timeout: 30000 });
  if (await page.$('.player')) {
    await key(BACK); await key(BACK);
  } else {
    await see('[data-key=play]');
    await shot('karta');
    await key(BACK);
  }
  await see('.row .card');

  // Menu boczne -> biblioteka -> serial.
  await key(LEFT, 8);
  assert.ok((await focused()).startsWith('tab-'), 'w lewo: menu boczne, jest ' + (await focused()));
  await goTo('tab-library', DOWN);
  await key(OK);
  await see('.grid .card');
  await shot('biblioteka');
  await key(UP);
  await goTo('lib-', LEFT);
  const seriesKey = await page.evaluate(() => [...document.querySelectorAll('.libs .btn')].find((b) => b.textContent === 'Seriale').getAttribute('data-key'));
  await goTo(seriesKey, RIGHT);
  await key(OK);
  await page.waitForFunction(() => document.querySelectorAll('.grid .card').length === 1);
  for (let i = 0; i < 4 && !(await page.$('.card.focus')); i++) await key(DOWN);
  await key(OK);
  await see('.episode');
  await shot('serial');
  await key(DOWN, 2); // przyciski -> sezon -> odcinek
  await shot('serial-odcinki');
  assert.ok(await page.$('.episode.focus'), 'da się dojść do odcinków, fokus: ' + (await focused()));

  // Odtwarzacz: start, przewijanie, napisy, powrót.
  await key(OK);
  await see('.player .osd:not(.hidden)').catch(async (e) => { await shot('blad'); console.log(await page.evaluate(() => { const v = document.querySelector('video'); return [document.querySelector('#app').innerHTML.slice(0, 600), v && [v.readyState, v.error && v.error.message, v.canPlayType('video/mp4; codecs="avc1.42E01E"'), v.src]]; })); throw e; });
  await page.waitForFunction(() => { const v = document.querySelector('video'); return v && v.currentTime > 1; }, null, { timeout: 30000 });
  await shot('odtwarzacz');
  await key(RIGHT);
  await key(OK); // −10 s
  await key(BACK);
  await see('.osd.hidden', { state: 'attached' }).catch(() => {});
  await key(RIGHT, 6);
  await page.waitForFunction(() => document.querySelector('video').currentTime > 50, null, { timeout: 15000 });
  await shot('przewiniete');
  await key(BACK);
  if (await page.$('.player')) await key(BACK);
  await see('.episode');
  assert.ok(await page.$('video') === null, 'odtwarzacz zamknięty');

  // Wstecz do startu, ustawienia i PIN.
  await key(BACK);
  await see('.grid .card');
  await key(LEFT, 8);
  await goTo('tab-settings', DOWN);
  await key(OK);
  await see('.option');
  await key(DOWN);
  await goTo('Ustaw PIN', DOWN, 4);
  await key(OK);
  await see('.pin');
  await shot('pin');
  await key(OK, 4);
  await page.waitForFunction(() => document.querySelector('#modal h2') && document.querySelector('#modal h2').textContent.includes('Powtórz'));
  await key(OK, 4);
  await page.waitForFunction(() => !document.querySelector('.pin'));
  await shot('ustawienia');
  await goTo('Konto', UP, 6);
  await key(OK);
  await see('.who');
  await key(OK);
  await see('.pin');
  await key(RIGHT); await key(OK, 4); // 2222
  await see('.pin .error:not(:empty)');
  await shot('pin-bledny');
  await key(LEFT); await key(OK, 4); // 1111
  await see('.hero');

  assert.deepStrictEqual(errors, []);
  if (mock) assert.ok(mock.reports.includes('Sessions/Playing') && mock.reports.includes('Sessions/Playing/Stopped'), 'raporty postępu: ' + mock.reports);
  console.log('OK');
  await browser.close();
  if (mock) mock.server.close();
})().catch((e) => { console.error(e); process.exit(1); });
