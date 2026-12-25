// Proces główny Electrona 1.6 (Chromium 56, jak w Tizen 4.0). Node 7.4, więc bez async.
const { app, BrowserWindow } = require('electron');
const http = require('http');
let win;
// Każdy przebieg zaczyna bez zapamiętanych profili.
app.setPath('userData', require('fs').mkdtempSync(require('path').join(require('os').tmpdir(), 'kinora-old-')));
app.on('ready', () => {
  win = new BrowserWindow({ width: 1920, height: 1080, useContentSize: true, frame: false, enableLargerThanScreen: true, webPreferences: { nodeIntegration: false, webSecurity: false } });
  win.loadURL('file://' + process.env.APP_INDEX);
  win.webContents.once('did-finish-load', () => {
    http.createServer((req, res) => {
      let body = '';
      req.setEncoding('utf8');
      req.on('data', (d) => (body += d));
      req.on('end', () => {
        if (req.url === '/shot') return win.capturePage((image) => res.end(image.toPNG()));
        win.webContents.executeJavaScript(body).then(
          (value) => res.end(JSON.stringify({ value: value })),
          (e) => res.end(JSON.stringify({ error: String(e && e.message || e) })));
      });
    }).listen(9223);
  });
});
