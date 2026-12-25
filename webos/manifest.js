// Manifest dla repo.webosbrew.org. Użycie: node manifest.js wersja plik.ipk
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const [version, ipk] = process.argv.slice(2);
const app = require('./appinfo.json');
const manifest = {
  id: app.id,
  version,
  type: app.type,
  title: app.title,
  appDescription: 'Jellyfin client with direct play, profiles and PIN (PL/EN/DE)',
  iconUri: 'https://raw.githubusercontent.com/gekomod/kinora/main/webos/largeIcon.png',
  sourceUrl: 'https://github.com/gekomod/kinora',
  rootRequired: false,
  // Ścieżka względem manifestu: oba pliki leżą w tym samym wydaniu.
  ipkUrl: path.basename(ipk),
  ipkHash: { sha256: crypto.createHash('sha256').update(fs.readFileSync(ipk)).digest('hex') },
};
fs.writeFileSync(path.join(path.dirname(ipk), app.id + '.manifest.json'), JSON.stringify(manifest, null, 2) + '\n');
