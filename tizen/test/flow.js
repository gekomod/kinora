// Przejście przez aplikację samym pilotem; działa na każdym obiekcie zachowującym się jak strona Playwrighta.
const assert = require('assert');
const path = require('path');

module.exports = async function flow(page, { server, shots, mock }) {
  const errors = [];
  page.on('pageerror', (e) => errors.push(e.message));

  let n = 0;
  const shot = async (name) => { await page.waitForTimeout(700); await page.screenshot({ path: path.join(shots, String(++n).padStart(2, '0') + '-' + name + '.png') }); };
  const key = async (code, times = 1) => {
    for (let i = 0; i < times; i++) {
      await page.evaluate((c) => {
        // Chrome 56 nie przyjmuje keyCode w konstruktorze KeyboardEvent.
        const event = new Event('keydown', { bubbles: true, cancelable: true });
        Object.defineProperty(event, 'keyCode', { value: c });
        (document.activeElement || document.body).dispatchEvent(event);
      }, code);
      await page.waitForTimeout(150);
      // Element z fokusem musi być widoczny na ekranie (przewijanie).
      const hidden = await page.evaluate(() => {
        const e = document.querySelector('.f.focus');
        if (!e || !e.getClientRects().length) return '';
        const r = e.getBoundingClientRect();
        return r.top < -8 || r.left < -8 || r.bottom > 1088 || r.right > 1928 ? e.textContent.trim() + ' ' + Math.round(r.left) + ',' + Math.round(r.top) : '';
      });
      assert.strictEqual(hidden, '', 'fokus poza ekranem: ' + hidden);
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
  // LG: „Wstecz” na pierwszym ekranie oddajemy systemowi (pytanie o wyjście albo ekran główny telewizora),
  // także gdy stoimy w polu tekstowym. Bez tej funkcji aplikacja zamyka się sama.
  const leaves = async (system) => {
    await page.evaluate((s) => {
      window.left_ = []; window.close_ = window.close; window.close = () => { window.left_.push('close'); };
      window.palm_ = window.PalmSystem; window.PalmSystem = s ? { platformBack: () => { window.left_.push('system'); } } : {};
    }, system);
    await key(461);
    return page.evaluate(() => { window.close = window.close_; window.PalmSystem = window.palm_; return window.left_.join(); });
  };
  assert.strictEqual(await leaves(true), 'system', '„Wstecz” na logowaniu oddajemy telewizorowi LG');
  assert.strictEqual(await leaves(false), 'close', 'bez funkcji systemu „Wstecz” zamyka aplikację');
  await page.evaluate(() => document.querySelector('.f.focus').focus());
  await page.keyboard.type(server);
  await key(OK);
  await see('input[type=password]');
  if (mock) {
    // Logowanie kodem: wygasły kod wraca do formularza, „Anuluj” zamyka okno, a zatwierdzony loguje bez hasła.
    const error = (text) => page.waitForFunction((t) => document.querySelector('.login .error').textContent.includes(t), text, { timeout: 15000 });
    await goTo('Zaloguj kodem', DOWN);
    mock.trouble.expired = true;
    await key(OK);
    await see('.dialog .code');
    await error('Kod wygasł');
    mock.trouble.expired = false;
    await key(OK);
    await see('.dialog .code');
    assert.strictEqual(await focused(), 'Anuluj');
    await key(OK);
    assert.ok(!(await page.$('.dialog')), '„Anuluj” zamyka okno z kodem');
    await key(OK);
    await see('.dialog .code');
    assert.strictEqual(await page.evaluate(() => document.querySelector('.dialog .code').textContent), '482 913');
    await shot('kod');
    await see('.who');
    // Dalej zwykłe logowanie hasłem, na czystym telewizorze.
    await page.evaluate(() => { localStorage.removeItem('kinora.profiles'); });
    await page.evaluate((s) => { App.stack = [{ name: 'login', params: { server: 'http://' + s } }]; render(); }, server);
    await see('input[type=password]');
  }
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
  assert.strictEqual(await leaves(true), 'system', '„Wstecz” na starcie oddajemy telewizorowi LG');
  await page.evaluate(() => { window.SAVER_DELAY = 1000; Saver.poke(); });
  await page.waitForSelector('.saver', { timeout: 10000 });
  await page.evaluate(() => document.dispatchEvent(new MouseEvent('mousemove', { bubbles: true, clientX: 5, clientY: 700 })));
  assert.ok(!(await page.$('.saver')), 'ruch kursora zamyka wygaszacz');
  await page.evaluate(() => { store.set('settings', Object.assign(settings(), { saver: false })); Saver.poke(); });
  await page.waitForTimeout(2500);
  assert.ok(!(await page.$('.saver')), 'wyłączony w ustawieniach');
  await page.evaluate(() => { store.set('settings', Object.assign(settings(), { saver: true })); window.SAVER_DELAY = 600000; Saver.poke(); });
  const mouse = (type, selector, fx = 0.5, more = {}) => page.evaluate((a) => {
    const e = document.querySelector(a.selector);
    const r = e.getBoundingClientRect();
    const init = Object.assign({ bubbles: true, cancelable: true, clientX: r.left + r.width * a.fx, clientY: r.top + r.height / 2 }, a.more);
    e.dispatchEvent(a.type === 'wheel' ? new WheelEvent(a.type, init) : new MouseEvent(a.type, init));
  }, { type, selector, fx, more });
  if (mock) {
  // Pilot Magic (kursor): najechanie zaznacza, kółko przewija, strzałki przesuwają rząd.
  await mouse('mousemove', '.row .card');
  assert.ok(await page.$('.row .card.focus'), 'najechanie kursorem zaznacza kafelek');
  const top = () => page.evaluate(() => document.querySelector('main.scroll').scrollTop);
  await mouse('wheel', '.row .card', 0.5, { deltaY: 120 });
  assert.ok((await top()) > 0, 'kółko przewija stronę');
  await mouse('wheel', '.row .card', 0.5, { deltaY: -120 });
  assert.strictEqual(await top(), 0, 'kółko wraca na górę');
  await page.evaluate(() => { document.querySelector('.row .card').closest('.row').style.width = '200px'; });
  await mouse('mousemove', '.row .card', 0.4);
  await mouse('click', '.arrow.right');
  assert.ok(await page.evaluate(() => document.querySelector('.row .card').closest('.row').scrollLeft > 0), 'strzałka przewija rząd');
  await page.evaluate(() => { const r = document.querySelector('.row .card').closest('.row'); r.style.width = ''; r.scrollLeft = 0; });
  // „W lewo” w przewiniętym rzędzie wraca o jeden kafelek, a nie do menu bocznego. Menu jest dopiero za pierwszym.
  const walk = await page.evaluate(() => {
    const row = [].slice.call(document.querySelectorAll('.row')).sort((x, y) => y.querySelectorAll('.card').length - x.querySelectorAll('.card').length)[0], cards = [].slice.call(row.querySelectorAll('.card'));
    const at = () => cards.indexOf(Nav.current);
    cards.forEach((c) => { c.style.width = '520px'; });
    Nav.focus(cards[0]);
    const steps = [];
    for (let i = 1; i < cards.length; i++) { Nav.move('right'); steps.push(at()); }
    for (let i = 1; i < cards.length; i++) { Nav.move('left'); steps.push(at()); }
    Nav.move('left');
    const menu = !!Nav.current.closest('.rail');
    cards.forEach((c) => { c.style.width = ''; });
    Nav.focus(document.querySelector('.row .card'));
    const n = cards.length, want = cards.map((c, i) => i).slice(1).concat(cards.map((c, i) => n - 1 - i).slice(1));
    return { n: n, steps: steps.join(), want: want.join(), menu: menu };
  });
  assert.ok(walk.n > 3, 'rząd jest dłuższy niż ekran');
  assert.strictEqual(walk.steps, walk.want, 'strzałki idą po kolei w przewiniętym rzędzie');
  assert.ok(walk.menu, 'z pierwszego kafelka w lewo jest menu boczne');
  // „Kontynuuj oglądanie”: logo filmu, a bez niego (albo gdy się nie wczyta) sam tytuł.
  const wide = await page.evaluate(() => {
    const show = (item) => { const c = card(Object.assign({ Type: 'Movie', Name: 'Tytuł' }, item), true); return c; };
    const logo = (c) => { const i = c.querySelector('.art .title-logo'); return i ? i.getAttribute('src').replace(/^.*Items/, 'Items').split('?')[0] : null; };
    const title = (c) => { const t = c.querySelector('.art strong'); return t ? t.textContent : null; };
    const broken = show({ Id: 'brak', ImageTags: { Logo: 'x' } });
    const first = logo(broken);
    broken.querySelector('.title-logo').onerror();
    const plain = show({ Id: 'm1' }), episode = show({ Id: 'e1', Type: 'Episode', Name: 'Odcinek', SeriesName: 'Serial', ParentLogoItemId: 's1' });
    return JSON.stringify([first, logo(broken), title(broken), logo(plain), title(plain), logo(episode), title(episode)]);
  });
  assert.strictEqual(wide, JSON.stringify(['Items/brak/Images/Logo', null, 'Tytuł', null, 'Tytuł', 'Items/s1/Images/Logo', null]), 'logo na szerokim kaflu');
  await key(UP, 6);
    // Baner sam się przesuwa, a fokus zostaje na tym samym przycisku.
    const shown = () => page.evaluate(() => document.querySelector('.hero .bg').getAttribute('src'));
    const first = await shown();
    await page.evaluate(() => { window.HERO_DELAY = 500; });
    await key(RIGHT); await key(RIGHT); await key(OK); // ręczne „›” uruchamia odliczanie z nowym czasem
    const second = await shown();
    await page.waitForFunction((src) => document.querySelector('.hero .bg').getAttribute('src') !== src, second, { timeout: 5000 });
    assert.strictEqual(await focused(), 'hero-next', 'po samoczynnej zmianie fokus zostaje na „›”');
    await page.evaluate(() => { window.HERO_DELAY = 600000; });
    await key(OK, 8);
    while ((await shown()) !== first) await key(OK);
    await goTo('hero', LEFT, 3);
    // Zwiastun na banerze: plik z serwera, potem (po przejściu dalej) ramka z YouTube.
    await page.evaluate((s) => { window.TRAILER_DELAY = 800; window.TRAILER_PAGE_TEST = 'http://' + s + '/fake-trailer.html'; }, server);
    await key(RIGHT); // zmiana fokusu w banerze uruchamia odliczanie od nowa
    await key(RIGHT);
    await key(OK); // następna pozycja
    await see('.hero iframe.trailer.on');
    await key(OK, 7); // 8 pozycji w udawanym serwerze: z powrotem na pierwszą
    await see('.hero video.trailer.on');
    await shot('zwiastun');
    await key(DOWN);
    assert.strictEqual(await page.$('.trailer'), null, 'zwiastun gaśnie po zejściu z banera');
    await key(UP);
    await goTo('hero', LEFT, 3);
    await page.evaluate(() => { window.TRAILER_DELAY = 600000; });
    // Film bez zwiastuna: LG nie szuka go w YouTube, bo nie ma do tego oficjalnego API. Samsung szuka.
    const searches = (lg) => page.evaluate((isLg) => {
      const fetch_ = window.fetch, palm = window.PalmSystem, asked = [];
      window.PalmSystem = isLg ? {} : undefined;
      window.fetch = (url) => { asked.push(String(url)); return Promise.reject(new Error('test')); };
      return findTrailer({ items0: () => Promise.resolve([]) }, { Id: 'bez' + isLg, Name: 'Bez zwiastuna' }).then((found) => {
        window.fetch = fetch_; window.PalmSystem = palm;
        return JSON.stringify([found, asked.some((u) => u.includes('youtube.com'))]);
      });
    }, lg);
    if (!process.env.ATOM) { // ten test w Chromium 38 nie czeka na obietnice
      assert.strictEqual(await searches(true), '[null,false]', 'LG nie szuka zwiastunów w YouTube');
      assert.strictEqual(await searches(false), '[null,true]', 'Samsung szuka zwiastunów w YouTube');
    }
  }
  await key(DOWN);
  assert.ok((await focused()).startsWith('view-'), 'w dół: kafle bibliotek, jest ' + (await focused()));
  await key(DOWN);
  await shot('start-rzad');
  await key(RIGHT);
  await key(OK);
  await page.waitForSelector('.player, .detail .hero', { timeout: 30000 });
  if (await page.$('.player')) {
    await see('.player .osd:not(.hidden)'); // wcześniej drugi „Wstecz” zamknąłby aplikację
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
  // Serwer pamięta pozycję z poprzedniego przebiegu; od niej przewijanie doszłoby do końca filmu.
  await page.evaluate(() => { document.querySelector('video').currentTime = 2; });
  await see('.osd-top h1, .osd-top img');
  await shot('odtwarzacz');
  // Wygaszacz: w czasie filmu nigdy, po dłuższej pauzie tak; pierwszy przycisk tylko go zamyka.
  const saver = () => page.evaluate(() => !!document.querySelector('.saver'));
  await page.evaluate(() => { window.SAVER_DELAY = 1500; Saver.poke(); });
  await page.waitForTimeout(3500);
  assert.ok(!(await saver()), 'film gra: bez wygaszacza');
  await key(19); // pauza
  await see('.saver');
  await page.waitForFunction(() => document.querySelector('.saver h2') && document.querySelector('.saver h2').textContent !== '');
  await shot('wygaszacz');
  await key(BACK);
  assert.ok(!(await saver()), 'przycisk zamyka wygaszacz');
  assert.ok(await page.$('.player'), '„Wstecz” tylko zamknęło wygaszacz, film został');
  await page.evaluate(() => { window.SAVER_DELAY = 600000; Saver.poke(); });
  await key(415); // gramy dalej
  if (mock) {
    // Menu napisów: wybór ścieżki, brak uprawnienia, brak wyników, pobranie i włączenie bez przerywania filmu.
    const text = (selector) => page.evaluate((s) => { const e = document.querySelector(s); return e ? e.textContent : ''; }, selector);
    const says = (selector, words) => page.waitForFunction((a) => { const e = document.querySelector(a[0]); return !!e && e.textContent.includes(a[1]); }, [selector, words], { timeout: 15000 });
    await page.evaluate(() => { window.SUBTITLE_PAUSE = 100; });
    await key(DOWN);
    await goTo('Napisy: ', RIGHT);
    await key(OK);
    await see('.dialog.wide');
    assert.strictEqual(await focused(), 'Wyłączone', 'fokus na bieżącym wyborze');
    await key(DOWN);
    await key(OK); // „Polski” z pliku
    await says('.subs', 'To są napisy testowe');
    // Przyciski nie zasłaniają napisów; po ich schowaniu napisy wracają na dół.
    const subtitles = () => page.evaluate(() => {
      const subs = document.querySelector('.subs').getBoundingClientRect(), title = document.querySelector('.osd h2').getBoundingClientRect();
      return { hidden: document.querySelector('.osd').classList.contains('hidden'), bottom: subs.bottom, title: title.top };
    });
    const above = await subtitles();
    assert.ok(!above.hidden && above.bottom <= above.title, 'napisy nad sterowaniem: ' + JSON.stringify(above));
    await key(BACK);
    const low = await subtitles();
    assert.ok(low.hidden && low.bottom > above.bottom + 100, 'napisy na dole bez sterowania: ' + JSON.stringify(low));
    await key(DOWN);
    await goTo('Napisy: ', RIGHT);
    await goTo('Napisy: Polski', RIGHT, 0);
    await key(OK);
    await shot('napisy-menu');
    mock.trouble.denied = true;
    await goTo('Szukaj napisów', DOWN, 4);
    await key(OK);
    await says('.dialog .list', 'nie może pobierać napisów');
    mock.trouble.denied = false;
    await key(RIGHT, 2);
    await key(OK); // niemieckie
    await says('.dialog .list', 'Nie znaleziono napisów');
    await key(BACK);
    assert.strictEqual(await text('.dialog h2'), 'Napisy', '„Wstecz” wraca do listy ścieżek');
    await goTo('Szukaj napisów', DOWN, 4);
    await key(OK);
    await says('.dialog .list', 'BluRay');
    await key(DOWN);
    assert.ok((await focused()).includes('1080p.BluRay'), 'na górze napisy pasujące do pliku, jest ' + (await focused()));
    await key(DOWN, 13); // cała lista daje się przewinąć
    await key(UP, 13);
    await shot('napisy-szukanie');
    const at = await page.evaluate(() => document.querySelector('video').currentTime);
    await key(OK);
    await says('.subs', 'To są pobrane napisy');
    assert.strictEqual(await page.$('.dialog'), null, 'okno zamyka się po pobraniu');
    assert.ok((await focused()).includes('Polski pobrany'), 'przycisk pokazuje nowe napisy, jest ' + (await focused()));
    assert.ok(await page.evaluate((t) => { const v = document.querySelector('video'); return !v.paused && v.currentTime >= t; }, at), 'film gra dalej');
    await shot('napisy-pobrane');
    mock.trouble.subtitles = -1;
    await goTo('−10 s', LEFT);
    await key(LEFT);
  }
  await key(RIGHT);
  await key(OK); // −10 s
  await key(BACK);
  await see('.osd.hidden', { state: 'attached' }).catch(() => {});
  await key(RIGHT, 6);
  await page.waitForFunction(() => document.querySelector('video').currentTime > 50, null, { timeout: 15000 });
  await shot('przewiniete');
  // Pasek postępu samym pilotem: strzałka w górę z przycisków, w bok przewija, OK zatwierdza, „Wstecz” rezygnuje.
  await key(BACK);
  await key(DOWN); // napisy i przyciski
  await key(UP);
  assert.ok(await page.$('.osd .bar.focus'), 'z przycisków da się wejść na pasek, fokus: ' + (await focused()));
  const clock = () => page.evaluate(() => document.querySelector('video').currentTime);
  const reaches = (low, high) => page.waitForFunction((a) => { const t = document.querySelector('video').currentTime; return t > a[0] && t < a[1]; }, [low, high], { timeout: 15000 });
  let was = await clock();
  await key(RIGHT, 4);
  assert.ok(await page.$('.osd .bar.focus'), 'przewijanie nie gubi paska');
  assert.ok(/^\d+:\d\d$/.test(await page.evaluate(() => { const e = document.querySelector('.osd .tip:not(.hidden)'); return e ? e.textContent : ''; })), 'nad paskiem widać czas');
  await shot('pasek');
  await reaches(was + 38, was + 50);
  was = await clock();
  await key(LEFT, 2);
  await key(OK); // OK przewija od razu, bez pauzy
  await reaches(was - 22, was - 12);
  assert.ok(!(await page.evaluate(() => document.querySelector('video').paused)), 'OK na pasku zatwierdza, a nie pauzuje');
  was = await clock();
  await key(RIGHT, 2);
  await key(BACK);
  await page.waitForTimeout(1200);
  assert.ok((await clock()) < was + 8, '„Wstecz” rezygnuje z przewijania');
  assert.ok(await page.$('.player .osd:not(.hidden)'), '„Wstecz” przy przewijaniu nie chowa paska');
  await key(OK);
  assert.ok(await page.evaluate(() => document.querySelector('video').paused), 'OK na pasku bez przewijania pauzuje');
  await key(OK);
  await key(DOWN);
  assert.ok(await page.$('.osd .actions .focus'), 'w dół wraca do przycisków');
  // Kursor w odtwarzaczu: klik i przeciąganie po pasku, kółko, klik w obraz.
  const time = () => page.evaluate(() => document.querySelector('video').currentTime);
  const near = (from, to) => page.waitForFunction((a) => { const t = document.querySelector('video').currentTime; return t > a[0] && t < a[1]; }, [from, to], { timeout: 15000 });
  await mouse('mousemove', '.player', 0.3);
  await see('.player .osd:not(.hidden)');
  await mouse('mousedown', '.osd .track', 0.5);
  await mouse('mouseup', '.osd .track', 0.5);
  await near(298, 320);
  await mouse('mousedown', '.osd .track', 0.5);
  await mouse('mousemove', '.osd .track', 0.8);
  const tip = await page.evaluate(() => document.querySelector('.osd .tip').textContent);
  assert.ok(/^(7:59|8:0\d)$/.test(tip), 'podpowiedź czasu pod kursorem: ' + tip);
  await mouse('mouseup', '.osd .track', 0.8);
  await near(478, 500);
  const before = await time();
  await mouse('wheel', '.player', 0.5, { deltaY: -120 });
  await mouse('wheel', '.player', 0.5, { deltaY: -120 });
  await near(before + 18, before + 40);
  const paused = () => page.evaluate(() => document.querySelector('video').paused);
  await mouse('mousedown', '.player', 0.3); await mouse('mouseup', '.player', 0.3); await mouse('click', '.player', 0.3);
  assert.ok(await paused(), 'klik w obraz pauzuje');
  await mouse('mousedown', '.player', 0.3); await mouse('mouseup', '.player', 0.3); await mouse('click', '.player', 0.3);
  assert.ok(!(await paused()), 'drugi klik wznawia');
  await key(BACK);
  if (await page.$('.player')) await key(BACK);
  await see('.episode');
  assert.ok(await page.$('video') === null, 'odtwarzacz zamknięty');
  if (mock) {
    // Transkodowanie tylko gdy trzeba: oryginał nie gra (całość w H.264), potem film z DTS (sam dźwięk).
    const transcoded = async (copy) => {
      await key(OK);
      await page.waitForFunction(() => { const v = document.querySelector('video'); return v && v.currentTime > 1 && v.src.includes('transcoded'); }, null, { timeout: 30000 });
      await see('.player .osd:not(.hidden)');
      assert.ok(await page.evaluate(() => document.querySelector('.osd h2').textContent.includes('Transkodowanie')), 'informacja o transkodowaniu');
      const asked = mock.trouble.asked.pop();
      assert.strictEqual(asked.DeviceProfile.TranscodingProfiles[0].VideoCodec, copy);
      await key(BACK); await key(BACK);
      if (await page.$('.player')) await key(BACK);
      await see('.episode');
    };
    await key(DOWN); // drugi odcinek: przeglądarka nie ma go jeszcze w pamięci
    mock.trouble.broken = true;
    await transcoded('h264');
    mock.trouble.broken = false;
    mock.trouble.audio = 'dts';
    await transcoded('h264,hevc');
    // Opus: LG prosi serwer o dźwięk, Samsung odtwarza oryginał.
    mock.trouble.audio = 'opus';
    await page.evaluate(() => { window.palm_ = window.PalmSystem; window.PalmSystem = {}; });
    await transcoded('h264,hevc');
    await page.evaluate(() => { window.PalmSystem = undefined; });
    await key(OK);
    await page.waitForFunction(() => { const v = document.querySelector('video'); return v && v.currentTime > 1; }, null, { timeout: 30000 });
    assert.ok(await page.evaluate(() => !document.querySelector('video').src.includes('transcoded')), 'Samsung odtwarza Opus z oryginału');
    assert.strictEqual(mock.trouble.asked.length, 0, 'Samsung nie prosi serwera przy Opus');
    await key(BACK);
    if (await page.$('.player')) await key(BACK);
    if (await page.$('.player')) await key(BACK);
    await see('.episode');
    // Xvid z nierównym zapisem klatek: Samsung od razu prosi serwer o obraz, a gdy serwer odmówi, gra oryginał.
    mock.trouble.audio = null;
    mock.trouble.video = 'mpeg4';
    mock.trouble.uneven = true;
    await transcoded('h264');
    mock.trouble.refuse = true;
    await key(OK);
    await page.waitForFunction(() => { const v = document.querySelector('video'); return v && v.currentTime > 1; }, null, { timeout: 30000 });
    assert.ok(await page.evaluate(() => !document.querySelector('video').src.includes('transcoded')), 'po odmowie serwera gra oryginał');
    assert.strictEqual(mock.trouble.asked.length, 1, 'serwer pytany raz');
    mock.trouble.asked.pop();
    mock.trouble.refuse = false;
    await key(BACK);
    if (await page.$('.player')) await key(BACK);
    if (await page.$('.player')) await key(BACK);
    await see('.episode');
    // Xvid zapisany równo gra z oryginału.
    mock.trouble.uneven = false;
    await key(OK);
    await page.waitForFunction(() => { const v = document.querySelector('video'); return v && v.currentTime > 1; }, null, { timeout: 30000 });
    assert.strictEqual(mock.trouble.asked.length, 0, 'równy Xvid bez serwera');
    mock.trouble.video = null;
    await key(BACK);
    if (await page.$('.player')) await key(BACK);
    if (await page.$('.player')) await key(BACK);
    await see('.episode');
    await page.evaluate(() => { window.PalmSystem = window.palm_; });
    mock.trouble.audio = null;
    assert.strictEqual(mock.trouble.stopped, 4, 'serwer dostaje prośbę o zakończenie transkodowania');
  }

  // Wstecz do startu, ustawienia i PIN.
  await key(BACK);
  await see('.grid .card');
  await key(LEFT, 8);
  await goTo('tab-settings', DOWN);
  await key(OK);
  await see('.option');
  // Język: z automatycznego (telewizor) przez polski i angielski na niemiecki i z powrotem.
  const title = () => page.evaluate(() => document.querySelector('main h1').textContent);
  await goTo('language', DOWN, 4);
  await key(OK, 2);
  assert.strictEqual(await title(), 'Settings');
  await key(OK);
  assert.strictEqual(await title(), 'Einstellungen');
  assert.strictEqual(await focused(), 'language', 'fokus zostaje na wyborze języka');
  await shot('ustawienia-de');
  await key(OK);
  assert.strictEqual(await title(), 'Ustawienia');
  await goTo('Konto', UP, 4);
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

  if (!mock) {
    // Prawdziwy serwer: prośba o transkodowanie daje działającą listę HLS.
    const playlist = await page.evaluate(() => App.api.items('Items', { recursive: true, includeItemTypes: 'Movie', limit: 1 }).then((list) => App.api.item(list[0].Id))
      .then((item) => App.api.transcode(item.Id, item.MediaSources[0].Id, undefined, false))
      .then((to) => fetch(to.url).then((r) => r.text()).then((text) => App.api.stopTranscode(to.session).then(() => text))));
    assert.ok(playlist.startsWith('#EXTM3U'), 'serwer przygotował strumień: ' + playlist.slice(0, 200));
  }
  assert.deepStrictEqual(errors, []);
  if (mock) assert.ok(mock.reports.includes('Sessions/Playing') && mock.reports.includes('Sessions/Playing/Stopped'), 'raporty postępu: ' + mock.reports);
};
