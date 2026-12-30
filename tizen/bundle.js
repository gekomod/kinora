// Kod Kinory dla Samsunga albo LG w jednym pliku, który aplikacja pobiera przy aktualizacji (patrz boot.js). Użycie: node bundle.js 0.1.95 Kinora-Samsung.json
// Dla LG trzeci argument to katalog z webos/build.js: node bundle.js 0.1.95 Kinora-LG.json ../webos/dist
const fs = require('fs');
const path = require('path');
const [version, out, app = __dirname] = process.argv.slice(2);
const read = (name) => fs.readFileSync(path.join(app, name), 'utf8').replace(/\r\n/g, '\n');
const build = /^0\.1\.(\d+)$/.exec(version || '');
if (!build || !out) throw new Error('Użycie: node bundle.js 0.1.95 Kinora-Samsung.json');
const files = [...read('index.html').matchAll(/src="js\/([a-z0-9]+\.js)"/g)].map((m) => m[1]);
const missing = fs.readdirSync(path.join(app, 'js')).filter((f) => !files.includes(f));
if (missing.length) throw new Error('index.html nie wczytuje: ' + missing);
fs.writeFileSync(out, JSON.stringify({
  version: +build[1],
  // Paczki Samsunga sprzed SHELL 2 blokują pobrany kod, więc mają poprosić o ponowną instalację. LG tego nie dotyczy.
  shell: app !== __dirname ? 1 : +/var SHELL = (\d+);/.exec(fs.readFileSync(path.join(__dirname, 'boot.js'), 'utf8'))[1],
  css: read('css/style.css'),
  js: files.map((name) => ({ name, text: read('js/' + name) })),
}));
