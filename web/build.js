// Składa Kinorę do przeglądarki z kodu telewizyjnego. Użycie: node build.js [katalog] [wersja]
// Wynik (kilka plików) trafia do repozytorium kinora-server, do wwwroot/app; serwer podaje go pod adresem /app.
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');

const out = path.resolve(process.argv[2] || path.join(__dirname, 'dist'));
const version = process.argv[3] || '0.1';
const tv = path.join(__dirname, '..', 'tizen');
const read = (...parts) => fs.readFileSync(path.join(...parts), 'utf8').replace(/\r\n/g, '\n');

const index = read(tv, 'index.html');
const scripts = [...index.matchAll(/<script src="(js\/[^"]+)"/g)].map((m) => m[1]);
if (scripts.length < 11 || scripts[scripts.length - 1] !== 'js/main.js') throw new Error('index.html zmienił kształt');

// Piksele telewizora (1920 na szerokość) zamieniamy na jednostkę, która zależy od okna.
const css = read(tv, 'css', 'style.css').replace(/\/\*[\s\S]*?\*\//g, '').replace(/(-?\d*\.?\d+)px/g, 'calc($1 * var(--u))') + read(__dirname, 'web.css');
const js = [`window.APP_VERSION='${version}';`, read(__dirname, 'web.js'), ...scripts.map((s) => read(tv, s))].join('\n;\n');
const hls = read(__dirname, 'vendor', 'hls.light.min.js').replace(/\n?\/\/# sourceMappingURL=.*\s*$/, '\n');
const mark = (text) => crypto.createHash('sha256').update(text).digest('hex').slice(0, 10);

const html = `<!DOCTYPE html>
<html lang="pl">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
  <meta name="theme-color" content="#0b1217">
  <meta name="apple-mobile-web-app-capable" content="yes">
  <meta name="mobile-web-app-capable" content="yes">
  <meta name="apple-mobile-web-app-status-bar-style" content="black-translucent">
  <meta name="apple-mobile-web-app-title" content="Kinora">
  <title>Kinora</title>
  <link rel="icon" href="/app/icon.png">
  <link rel="apple-touch-icon" href="/app/icon.png">
  <link rel="manifest" href="/app/app.webmanifest">
  <link rel="stylesheet" href="/app/app.css?v=${mark(css)}">
</head>
<body>
  <div id="app"></div>
  <div id="modal"></div>
  <script src="/app/hls.js?v=${mark(hls)}"></script>
  <script src="/app/app.js?v=${mark(js)}"></script>
</body>
</html>
`;
const manifest = { name: 'Kinora', short_name: 'Kinora', start_url: '/app', scope: '/app', display: 'standalone', background_color: '#0b1217', theme_color: '#0b1217', icons: [{ src: '/app/icon.png', sizes: '400x400', type: 'image/png' }] };

fs.rmSync(out, { recursive: true, force: true });
fs.mkdirSync(out, { recursive: true });
for (const [name, text] of Object.entries({ 'index.html': html, 'app.css': css, 'app.js': js, 'hls.js': hls, 'app.webmanifest': JSON.stringify(manifest, null, 2) + '\n', 'hls.js-LICENSE.txt': read(__dirname, 'vendor', 'hls.js-LICENSE.txt') })) fs.writeFileSync(path.join(out, name), text);
fs.copyFileSync(path.join(__dirname, 'icon.png'), path.join(out, 'icon.png'));
