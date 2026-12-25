// Składa aplikację dla LG z tego samego kodu co dla Samsunga. Użycie: node build.js [katalog] [wersja]
const fs = require('fs');
const path = require('path');
const postcss = require('postcss');
const autoprefixer = require('autoprefixer');
const old = require('./babel');

const out = path.resolve(process.argv[2] || path.join(__dirname, 'dist'));
const version = process.argv[3] || '0.1.0';
const tv = path.join(__dirname, '..', 'tizen');
const read = (file) => fs.readFileSync(file, 'utf8');
const write = (name, text) => fs.writeFileSync(path.join(out, name), text);

fs.rmSync(out, { recursive: true, force: true });
fs.mkdirSync(path.join(out, 'js'), { recursive: true });
fs.mkdirSync(path.join(out, 'css'));

for (const name of fs.readdirSync(path.join(tv, 'js'))) write('js/' + name, old(read(path.join(tv, 'js', name))));
write('js/polyfills.js', [
  read(require.resolve('core-js-bundle/minified.js')),
  read(path.join(path.dirname(require.resolve('whatwg-fetch/package.json')), 'dist', 'fetch.umd.js')),
  read(path.join(__dirname, 'dom.js')),
].join(';\n'));

const css = postcss([autoprefixer({ overrideBrowserslist: ['Chrome 38', 'Safari 8'] })]).process(read(path.join(tv, 'css', 'style.css')), { from: undefined }).css;
write('css/style.css', css);

const index = read(path.join(tv, 'index.html'));
const html = index
  .replace(/\s*<object id="av"[^>]*><\/object>/, '')
  .replace(/\s*<script src="\$WEBAPIS[^"]*"><\/script>/, '')
  .replace('<script src="js/lib.js"></script>', `<script src="js/polyfills.js"></script>\n  <script>window.APP_VERSION='${version}';</script>\n  <script src="js/lib.js"></script>`);
if (html.includes('$WEBAPIS') || !html.includes('polyfills.js')) throw new Error('index.html zmienił kształt');
write('index.html', html);

write('appinfo.json', JSON.stringify({ ...JSON.parse(read(path.join(__dirname, 'appinfo.json'))), version }, null, 2));
for (const icon of ['icon.png', 'largeIcon.png']) fs.copyFileSync(path.join(__dirname, icon), path.join(out, icon));
