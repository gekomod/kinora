// Proces główny atom-shell 0.19 (Chromium 38, jak w LG webOS 3 z 2016 r.). Stary Node, więc ES5.
var app = require('app');
var BrowserWindow = require('browser-window');
var win;
app.commandLine.appendSwitch('remote-debugging-port', '9222');
app.on('ready', function () {
  win = new BrowserWindow({ width: 1920, height: 1080, 'use-content-size': true, frame: false, 'enable-larger-than-screen': true, 'node-integration': false, 'web-preferences': { 'web-security': false } });
  win.loadUrl('file://' + process.env.APP_INDEX);
});
