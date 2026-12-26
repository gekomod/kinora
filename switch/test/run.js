// Przejście przez wersję na komputer z udawanym serwerem. Użycie: ./build_pc.sh /tmp/kinora-pc && xvfb-run -a node test/run.js /tmp/kinora-pc
const assert = require('assert');
const http = require('http');
const https = require('https');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { spawn, execFileSync } = require('child_process');

(async () => {
  const video = '/tmp/kinora-mock.mp4';
  if (!fs.existsSync(video)) execFileSync('ffmpeg', ['-loglevel', 'error', '-f', 'lavfi', '-i', 'testsrc2=size=640x360:rate=24', '-t', '600', '-c:v', 'libx264', '-preset', 'ultrafast', '-pix_fmt', 'yuv420p', '-g', '48', '-movflags', '+faststart', video]);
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
