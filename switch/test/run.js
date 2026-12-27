// Przejście przez wersję na komputer z udawanym serwerem. Użycie: ./build_pc.sh /tmp/kinora-pc && xvfb-run -a node test/run.js /tmp/kinora-pc
const assert = require('assert');
const http = require('http');
const https = require('https');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { spawn, execFileSync } = require('child_process');

(async () => {
  const video = '/tmp/kinora-mock-dzwiek.mp4';
  if (!fs.existsSync(video)) execFileSync('ffmpeg', ['-loglevel', 'error', '-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=24', '-f', 'lavfi', '-i', 'sine=frequency=440:sample_rate=48000', '-c:a', 'aac', '-t', '600', '-c:v', 'libx264', '-preset', 'ultrafast', '-pix_fmt', 'yuv420p', '-g', '48', '-movflags', '+faststart', video]);
  const mock = await require('../../tizen/test/mock').start(8098, video);
  const shots = path.resolve(process.env.SHOTS || 'screens');
  fs.mkdirSync(shots, { recursive: true });
  const data = fs.mkdtempSync(path.join(os.tmpdir(), 'kinora-switch-'));
  const run = (steps, typed) => new Promise((resolve, reject) => {
    const app = spawn(process.argv[2], [], { stdio: 'inherit', env: { ...process.env, LANG: 'pl_PL.UTF-8', KINORA_DATA: data, KINORA_MUTE: '1', KINORA_TYPE: typed || '', KINORA_SCRIPT: steps.join(',') } });
    const timer = setTimeout(() => app.kill('SIGKILL'), 90000);
    app.on('exit', (code, signal) => { clearTimeout(timer); code === 0 ? resolve() : reject(new Error('aplikacja: ' + (signal || code))); });
  });
  const shot = (name) => 'shot:' + path.join(shots, name + '.png');
  const settings = () => JSON.parse(fs.readFileSync(path.join(data, 'settings.json'), 'utf8'));
  try {
    // Logowanie kodem: anulowanie zamyka okno, wygasły kod wraca do formularza, zatwierdzony loguje bez hasła.
    const code = ['a', 'down', 'down', 'down', 'down', 'a', 'wait'];
    mock.trouble.expired = true;
    await run([...code, shot('00-kod-wygasl'), 'down', 'a'], '127.0.0.1:8098');
    assert.ok(!settings().token, 'wygasły kod nie loguje');
    mock.trouble.expired = false;
    await run([...code, shot('00-kod'), 'b', 'wait', 'wait', 'down', 'a'], '127.0.0.1:8098');
    assert.ok(!settings().token, 'anulowany kod nie loguje');
    await run([...code, 'wait', 'wait', shot('00-kod-start')], '127.0.0.1:8098');
    assert.strictEqual(settings().token, 't', 'zatwierdzony kod loguje');
    fs.rmSync(path.join(data, 'settings.json'));
    await run([shot('01-logowanie'), 'down', 'down', 'down', 'down', 'down', 'a', shot('00-english'), 'a', 'a', 'up', 'up', 'up', 'up', 'up', 'a', 'down', 'a', 'down', 'a', 'down', 'a', 'wait', shot('02-start')], '127.0.0.1:8098;test;test1234');
    assert.ok(fs.readFileSync(path.join(data, 'settings.json'), 'utf8').includes('"token":"t"'), 'logowanie zapamiętane');
    assert.ok(fs.readFileSync(path.join(data, 'settings.json'), 'utf8').includes('"language":"pl"'), 'język zapamiętany');
    // Kontynuuj oglądanie -> film -> wznowienie.
    await run(['wait', 'a', shot('03-film'), 'a', 'wait', shot('04-odtwarzacz'), 'right', 'a', 'b', 'wait']);
    assert.ok(mock.reports.includes('Sessions/Playing'), 'start zgłoszony');
    // Lewy górny fragment filmu testowego jest kolorowy; czerń oznacza, że obraz się nie rysuje.
    const colored = (name) => Math.max(...execFileSync('ffmpeg', ['-loglevel', 'error', '-i', path.join(shots, name + '.png'), '-vf', 'crop=1:1:100:300', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'])) > 60;
    assert.ok(colored('04-odtwarzacz'), 'obraz filmu widoczny');
    assert.ok(mock.reports.includes('Sessions/Playing/Stopped'), 'koniec zgłoszony');
    assert.strictEqual(mock.trouble.asked.length, 0, 'oryginał bez transkodowania');
    // Oryginał nie gra: serwer przygotowuje strumień.
    mock.trouble.broken = true;
    await run(['wait', 'a', 'a', 'wait', shot('05-transkodowanie'), 'b', 'wait']);
    mock.trouble.broken = false;
    assert.strictEqual(mock.trouble.asked.length, 1, 'prośba o transkodowanie');
    assert.strictEqual(mock.trouble.stopped, 1, 'transkodowanie zakończone');
    assert.ok(colored('05-transkodowanie'), 'obraz po transkodowaniu widoczny');
    // Biblioteki -> Seriale -> serial; potem rzędy na starcie i siatka filmów.
    await run(['wait', 'down', 'down', 'right', 'a', 'wait', shot('06-biblioteka'), 'b', 'down', 'down', 'right', 'wait', shot('07-rzedy')]);
    await run(['wait', 'down', 'down', 'a', 'wait', shot('08-siatka')]);
    // Samym palcem: logowanie, przewijanie, film, pasek postępu i powrót.
    fs.rmSync(path.join(data, 'settings.json'));
    await run(['tap:640:209', 'tap:640:285', 'tap:640:361', shot('15-dotyk-logowanie'), 'tap:640:436', 'wait', 'expect:home',
      'swipe:640:600:640:150', 'wait', 'expect:top', shot('16-dotyk-w-dol'), 'swipe:640:200:640:700', 'wait', 'swipe:640:200:640:700', 'wait', 'expect:start',
      'tap:183:210', 'wait', 'expect:detail', shot('17-dotyk-film'), 'tap:1147:44', 'expect:home',
      'tap:183:210', 'wait', 'tap:530:506', 'wait', 'expect:player', 'expect:osd', 'tap:640:200', 'expect:no-osd', 'tap:640:200', 'expect:osd', shot('18-dotyk-odtwarzacz'),
      'swipe:300:628:900:628', 'wait', 'expect:late', 'expect:osd', 'tap:400:684', 'wait', 'expect:paused', shot('19-dotyk-pauza'), 'tap:118:684', 'expect:detail'], '127.0.0.1:8098;test;test1234');
    await run(['wait', 'down', 'down', 'down', 'swipe:900:250:300:250', 'wait', 'expect:aside', 'expect:home', shot('20-dotyk-w-bok'),
      'up', 'tap:183:210', 'wait', 'expect:grid', 'tap:330:210', 'wait', 'expect:detail', 'b', 'expect:grid']);
    // Wzmocnienie dźwięku: strzałka w górę w czasie filmu, potem zapamiętane i na przycisku dotykowym.
    const loud = async (name, steps) => {
      process.env.KINORA_PCM = path.join(data, name + '.wav');
      await run(steps);
      const log = require('child_process').spawnSync('ffmpeg', ['-hide_banner', '-i', process.env.KINORA_PCM, '-af', 'volumedetect', '-f', 'null', '-'], { encoding: 'utf8' }).stderr;
      fs.rmSync(process.env.KINORA_PCM);
      delete process.env.KINORA_PCM;
      return Number(/max_volume: (\S+) dB/.exec(log)[1]);
    };
    const normal = await loud('zwykly', ['wait', 'a', 'a', 'wait', 'b', 'wait']);
    await run(['wait', 'a', 'a', 'wait', ...Array(21).fill('up'), 'expect:player', 'expect:osd', shot('24-glosnosc'), 'wait', 'expect:player', 'b', 'wait']);
    assert.strictEqual(settings().boost, 200, 'wzmocnienie zapamiętane');
    const boosted = await loud('glosny', ['wait', 'a', 'a', 'wait', 'b', 'wait']);
    console.log('głośność', normal, boosted);
    assert.ok(Math.abs(boosted - normal - 10) < 1.5, `200% ma dać +10 dB: ${normal} -> ${boosted}`);
    await run(['wait', 'a', 'a', 'wait', 'tap:640:200', 'tap:640:200', 'expect:osd', shot('25-glosnosc-dotyk'), 'tap:1130:684', 'expect:player', 'b', 'wait']);
    assert.strictEqual(settings().boost, 100, 'po 200% przycisk wraca do 100%');
    // Przewijanie palcem po obrazie: w prawo i z powrotem; w pionie nic się nie dzieje.
    await run(['wait', 'a', 'wait', 'tap:530:506', 'wait', 'expect:player', 'expect:early', 'swipe:300:300:940:310', 'wait', 'expect:swiped', 'swipe:640:500:650:470', 'wait', 'expect:swiped',
      'swipe:1100:300:200:300', 'wait', 'expect:early', 'drag:300:300:800:300', shot('26-przewijanie-palcem')]);
    // Jasność: kafelek zmienia się od razu i zostaje zapamiętany.
    await run(['wait', 'expect:libraries', 'x', 'expect:settings', 'down', 'a', shot('27-jasnosc'), 'b', 'expect:home']);
    assert.strictEqual(settings().brightness, 150, 'jasność zapamiętana');
    await run(['wait', 'a', 'wait', 'tap:530:506', 'wait', 'expect:player', shot('28-rozjasniony'), 'b', 'wait', 'b', 'expect:home', 'x', 'down', 'a', 'a', 'a']);
    assert.strictEqual(settings().brightness, 80, 'kolejne naciśnięcia zmniejszają jasność');
    // Ciemne tło licznika w rogu filmu ma stałą barwę, więc widać na nim samo rozjaśnienie.
    const dark = (name) => Math.max(...execFileSync('ffmpeg', ['-loglevel', 'error', '-i', path.join(shots, name + '.png'), '-vf', 'crop=8:8:16:56,scale=1:1:flags=area', '-frames:v', '1', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-']));
    const [plain, bright] = [dark('24-glosnosc'), dark('28-rozjasniony')];
    console.log('jasność', plain, bright);
    assert.ok(plain > 20 && Math.abs(bright / plain - 1.5) < 0.15, `150% ma dać obraz jaśniejszy o połowę: ${plain} -> ${bright}`);
    // Ustawienia pod zębatką: padem i palcem. Zmiana języka zostaje w ustawieniach i zmienia też start.
    await run(['wait', 'up', 'expect:gear', shot('32-zebatka'), 'a', 'expect:settings', 'down', 'down', 'a', 'b', 'expect:home', 'expect:gear', 'down', 'a', 'wait', 'expect:detail', 'b',
      'tap:1204:44', 'expect:settings', shot('33-ustawienia'), 'tap:300:143', 'expect:settings', 'wait', shot('34-settings'), 'tap:1147:44', 'expect:home', shot('35-home')]);
    assert.strictEqual(settings().saver, false, 'wygaszacz wyłączony w ustawieniach');
    assert.strictEqual(settings().language, 'en', 'język zmieniony w ustawieniach');
    fs.writeFileSync(path.join(data, 'settings.json'), JSON.stringify({ ...settings(), saver: true, language: 'pl' }));
    // Gesty w filmie: po lewej jasność, po prawej głośność, dwa stuknięcia to pauza, przytrzymanie przyspiesza.
    const set = (changes) => fs.writeFileSync(path.join(data, 'settings.json'), JSON.stringify({ ...settings(), ...changes }));
    const film = ['wait', 'a', 'a', 'wait', 'expect:player'];
    set({ boost: 100, brightness: 80 });
    await run([...film, 'swipe:300:200:300:400', 'expect:player', 'expect:early', 'double:640:200', 'wait', 'expect:paused', 'double:640:200', 'wait', 'expect:playing',
      'hold:640:300', 'wait', 'expect:fast', shot('29-szybciej'), 'release', 'expect:no-fast', 'expect:playing', 'drag:300:400:300:200', shot('30-jasnosc-palcem'), 'release', 'b', 'wait']);
    assert.ok(settings().brightness > 60 && settings().brightness < 100, 'jasność w dół i w górę: ' + settings().brightness);
    set({ brightness: 80 });
    await run([...film, 'swipe:300:200:300:400', 'b', 'wait']);
    assert.ok(settings().brightness > 30 && settings().brightness < 50, 'jasność palcem: ' + settings().brightness);
    assert.strictEqual(settings().boost, 100, 'lewa strona nie rusza głośności');
    // Zapis do pliku wyprzedza obraz, więc po geście cofamy film: dźwięk idzie od nowa, już z nową mocą.
    const raised = await loud('palcem', [...film.slice(0, 4), 'swipe:1000:560:1000:60', 'wait', 'left', 'wait', 'b', 'wait']);
    const level = settings().boost;
    assert.ok(level > 180 && level < 200, 'głośność palcem: ' + level);
    assert.ok(Math.abs(raised - normal - (level - 100) / 10) < 1.5, `głośność zmieniona w trakcie filmu: ${normal} -> ${raised} przy ${level}%`);
    const twice = await loud('dwa-razy', [...film.slice(0, 4), 'drag:1000:60:1000:560', shot('31-glosnosc-palcem'), 'release', 'swipe:1000:560:1000:60', 'wait', 'left', 'wait', 'b', 'wait']);
    assert.ok(Math.abs(twice - raised) < 1.5, `moc filtra zmienia się w obie strony: ${raised} -> ${twice}`);
    set({ boost: 50 });
    const quiet = await loud('cicho', [...film.slice(0, 4), 'b', 'wait']);
    console.log('głośność palcem', normal, raised, twice, quiet);
    assert.ok(normal - quiet > 12, `50% ma być ciszej: ${normal} -> ${quiet}`);
    set({ boost: 100, brightness: 0 });
    // Aktualizacja: okno samo przy starcie, „Później” je ucisza, zły plik niczego nie psuje, dobry podmienia aplikację.
    const self = path.join(data, 'Kinora.nro');
    const fresh = require('crypto').randomBytes(3000001);
    const sha = require('crypto').createHash('sha256').update(fresh).digest('hex');
    let release = 5, digest = sha;
    const github = http.createServer((req, res) => {
      if (req.url === '/Kinora.nro') return res.end(fresh);
      assert.ok(!req.headers.authorization, 'token serwera filmów nie idzie do GitHuba');
      res.end(JSON.stringify({ tag_name: 'v0.1.' + release, assets: [{ name: 'inny.apk' }, { name: 'Kinora.nro', browser_download_url: 'http://127.0.0.1:8097/Kinora.nro', digest: 'sha256:' + digest }] }));
    }).listen(8097);
    Object.assign(process.env, { KINORA_UPDATE: 'http://127.0.0.1:8097/latest', KINORA_SELF: self });
    fs.writeFileSync(self, 'stara');
    await run(['wait', 'expect:offer', shot('21-nowa-wersja'), 'b', 'expect:no-notice', 'expect:home']);
    assert.strictEqual(settings().skippedUpdate, 5, 'odłożona wersja zapamiętana');
    // Kafelek z wersją pyta mimo odłożenia; bez nowszej wersji mówi, że jest najnowsza.
    const tile = ['wait', 'expect:no-notice', 'x', 'down', 'down', 'down', 'a', 'wait'];
    digest = '0'.repeat(64);
    await run([...tile, 'expect:offer', 'tap:495:436', 'wait', 'expect:update-failed', shot('22-nieudana'), 'tap:785:436', 'expect:no-notice']);
    assert.strictEqual(fs.readFileSync(self, 'utf8'), 'stara', 'zły plik nie podmienia aplikacji');
    release = 1;
    await run([...tile, 'expect:current', shot('23-najnowsza'), 'a', 'expect:no-notice']);
    release = 6;
    digest = sha;
    await run(['wait', 'expect:offer', 'a', 'wait', 'expect:grid']);  // aplikacja kończy się sama, więc ostatni krok się nie wykona
    assert.ok(fs.readFileSync(self).equals(fresh), 'aplikacja podmieniona');
    assert.deepStrictEqual(fs.readdirSync(data).filter((f) => /\.(new|old)$/.test(f)), [], 'bez resztek');
    delete process.env.KINORA_UPDATE;
    github.close();
    github.closeAllConnections();
    // Serwer po https: film musi iść przez pośrednika w aplikacji (FFmpeg na Switchu nie ma TLS).
    const [key, cert] = ['key.pem', 'cert.pem'].map((f) => path.join(data, f));
    execFileSync('openssl', ['req', '-x509', '-newkey', 'rsa:2048', '-nodes', '-days', '1', '-subj', '/CN=127.0.0.1', '-addext', 'subjectAltName=IP:127.0.0.1', '-keyout', key, '-out', cert], { stdio: 'ignore' });
    const agents = [];
    const front = https.createServer({ key: fs.readFileSync(key), cert: fs.readFileSync(cert) }, (req, res) => {
      if (req.url.includes('/stream')) agents.push(req.headers['user-agent'] || '');
      req.pipe(http.request({ port: 8098, path: req.url, method: req.method, headers: req.headers }, (answer) => { res.writeHead(answer.statusCode, answer.headers); answer.pipe(res); }));
    }).listen(8443);
    fs.writeFileSync(path.join(data, 'settings.json'), JSON.stringify({ server: 'https://127.0.0.1:8443', token: 't', userId: 'u', deviceId: 'd', language: 'pl' }));
    process.env.KINORA_CA = cert;
    await run(['wait', 'a', 'a', 'wait', shot('09-https'), 'right', 'wait', 'b', 'wait']);
    front.close();
    front.closeAllConnections();
    assert.ok(agents.length > 0 && agents.every((a) => !a.startsWith('Lavf')), 'film pobrany przez pośrednika: ' + agents);
    assert.ok(colored('09-https'), 'obraz z serwera https widoczny');
    // Wygaszacz: po bezczynności tak, w czasie filmu nie, na pauzie tak; pierwszy przycisk tylko go zamyka.
    fs.writeFileSync(path.join(data, 'settings.json'), JSON.stringify({ server: 'http://127.0.0.1:8098', token: 't', userId: 'u', deviceId: 'd', language: 'pl' }));
    process.env.KINORA_SAVER = '4';
    const before = mock.reports.length;
    await run(['wait', 'saver:off', 'idle', 'saver:on', shot('10-wygaszacz'), 'a', 'saver:off', shot('11-po-wygaszaczu')]);
    assert.strictEqual(mock.reports.length, before, 'przycisk tylko zamknął wygaszacz');
    await run(['wait', 'a', 'a', 'idle', 'saver:off', shot('12-film-bez-wygaszacza'), 'a', 'idle', 'saver:on', shot('13-pauza-wygaszacz'), 'b', 'saver:off', shot('14-pauza'), 'b', 'wait']);
    delete process.env.KINORA_SAVER;
    console.log('OK');
    process.exit(0);
  } finally {
    mock.server.close();
  }
})().catch((e) => { console.error(e); process.exit(1); });
