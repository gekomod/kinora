// Cała aplikacja sterowana samym pilotem (klawiszami) w Chrome. JELLYFIN=adres prawdziwego serwera albo mock.
const { chromium } = require('playwright');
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
  const page = await browser.newPage({ viewport: { width: 1920, height: 1080 }, locale: 'pl-PL' });
  await page.goto('file://' + path.resolve(process.env.APP_INDEX || path.join(__dirname, '..', 'index.html')));
  await require('./flow')(page, { server, shots, mock });
  console.log('OK');
  await browser.close();
  if (mock) mock.server.close();
})().catch((e) => { console.error(e); process.exit(1); });
