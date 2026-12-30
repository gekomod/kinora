// Start na Samsungu i LG: uruchamia kod z paczki albo nowszy, pobrany wcześniej z wydania na GitHubie.
// Telewizor nie pozwala aplikacji podmienić paczki .wgt ani .ipk, ale cała Kinora to skrypty i styl, a te można trzymać w pamięci aplikacji.
// Ten plik jest tylko w paczce i sam się nie aktualizuje. Do index.html wstawia go package.sh, a dla LG webos/build.js.
(function () {
  var SHELL = 2; // 2: config.xml pozwala uruchomić pobrany kod; zwiększ, gdy nowy kod wymaga nowej paczki (inny index.html, uprawnienia, ten plik)
  var CONFIG = window.BOOT; // {version, files, asset, url, prefix, mirror} z package.sh albo webos/build.js
  var HEALTHY_AFTER = CONFIG.healthyAfter || 8000;

  function build(version) { var m = /^v?0\.1\.(\d+)$/.exec(version || ''); return m ? +m[1] : 0; }
  function read(key) { try { return JSON.parse(localStorage.getItem('kinora.boot.' + key)); } catch (e) { return null; } }
  function write(key, value) {
    if (value === null) localStorage.removeItem('kinora.boot.' + key);
    else localStorage.setItem('kinora.boot.' + key, JSON.stringify(value));
  }

  // state: good – numer sprawdzonego kodu, next – pobrany, jeszcze niesprawdzony, tries – ile razy próbował ruszyć, bad – ten nie działa.
  var packaged = build(CONFIG.version), state = read('state') || {};
  function save() { try { write('state', state); } catch (e) { /* brak miejsca */ } }
  function drop(name) { if (state[name]) { try { write('code.' + state[name], null); } catch (e) { /* nic */ } } delete state[name]; }
  function reject() { state.bad = state.next; drop('next'); delete state.tries; save(); }

  // Gdy telewizor blokuje kod wstawiony wprost (CSP), pobrany nie ruszy i nie zgłosi błędu: zostaje ten z paczki.
  var probe = document.createElement('script');
  probe.text = 'window.BOOT.inline = true;';
  document.body.appendChild(probe);
  if (!CONFIG.inline) { drop('good'); drop('next'); delete state.tries; }

  if (state.good && state.good <= packaged) drop('good');
  if (state.next && state.next <= packaged) drop('next');
  // Dwa starty bez potwierdzenia: jeden mógł przerwać użytkownik.
  if (state.next && state.tries >= 2) reject();
  var running = state.next || state.good || 0, code = running ? read('code.' + running) : null;
  if (running && !(code && code.shell <= SHELL && code.js)) {
    if (running === state.next) reject(); else drop('good');
    running = state.good || 0;
    code = running ? read('code.' + running) : null;
    if (!code) running = 0;
  }
  var trial = !!running && running === state.next;
  if (trial) state.tries = (state.tries || 0) + 1;
  save();

  window.APP_VERSION = running ? '0.1.' + running : CONFIG.version;
  var failed = false;
  function fallBack() {
    if (failed) return;
    failed = true;
    if (trial) reject(); else { state.bad = running; drop('good'); save(); }
    location.reload();
  }

  if (!running) {
    // async = false: pliki ruszają po kolei, a strona nie czeka na nie z narysowaniem tła.
    CONFIG.files.forEach(function (name) {
      var script = document.createElement('script');
      script.async = false;
      script.src = 'js/' + name;
      document.body.appendChild(script);
    });
  } else {
    // Błąd przy samym wczytywaniu przychodzi, zanim powstanie Boot.
    if (trial) window.addEventListener('error', function (e) { if (e.message && !(Boot && Boot.healthy)) fallBack(); });
    var link = document.querySelector('link[rel=stylesheet]'), style = document.createElement('style');
    style.textContent = code.css;
    link.parentNode.replaceChild(style, link);
    // Każdy plik osobno, w tej samej kolejności co w paczce.
    code.js.forEach(function (file) {
      if (failed) return;
      var script = document.createElement('script');
      script.text = file.text + '\n//# sourceURL=' + file.name;
      document.body.appendChild(script);
    });
  }

  function get(url, type, done) {
    var request = new XMLHttpRequest();
    request.open('GET', url);
    request.responseType = type;
    request.timeout = 60000;
    request.onload = function () { done(request.status === 200 ? request.response : null); };
    request.onerror = request.ontimeout = function () { done(null); };
    request.send();
  }

  var Boot = window.Boot = {
    healthy: !trial, status: '', ready: 0, changed: null,
    // Wynik w status: checking, current, loading, ready, rejected (ta wersja nie ruszyła), package (trzeba nowej paczki), failed.
    check: function (again) {
      if (Boot.status === 'checking' || Boot.status === 'loading' || Boot.status === 'ready') return;
      function set(status) { Boot.status = status; if (Boot.changed) Boot.changed(); }
      set('checking');
      get(CONFIG.url, 'text', function (text) {
        var release, asset;
        try {
          release = JSON.parse(text);
          asset = release.assets.filter(function (a) { return a.name === CONFIG.asset; })[0];
        } catch (e) { return set('failed'); }
        var latest = build(release && release.tag_name);
        if (!latest) return set('failed');
        if (latest <= Math.max(running, packaged) || !asset) return set('current');
        Boot.latest = latest;
        if (!CONFIG.inline) return set('package');
        if (latest === state.bad && again !== true) return set('rejected');
        var digest = /^sha256:([0-9a-f]{64})$/.exec(asset.digest || '');
        // LG pobiera ten sam plik z adresu, który pozwala na to aplikacji (CORS); pliki wydań na to nie pozwalają.
        var source = CONFIG.mirror ? CONFIG.mirror + latest + '.json' : String(asset.browser_download_url);
        if (!digest || source.indexOf(CONFIG.mirror || CONFIG.prefix) !== 0) return set('failed');
        set('loading');
        get(source, 'arraybuffer', function (buffer) {
          try {
            if (!buffer || sha256(new Uint8Array(buffer)) !== digest[1]) return set('failed');
            var fresh = JSON.parse(new TextDecoder('utf-8').decode(buffer));
            if (fresh.version !== latest || !fresh.js.length || !fresh.css) return set('failed');
            if (fresh.shell > SHELL) return set('package');
            write('code.' + latest, fresh);
          } catch (e) { return set('failed'); }
          if (state.next !== latest) drop('next');
          state.next = latest;
          state.tries = 0;
          delete state.bad;
          save();
          Boot.ready = latest;
          set('ready');
        });
      });
    }
  };

  function sha256(bytes) {
    var K = [], H = [], n = 2, i;
    function fraction(x) { return ((x - Math.floor(x)) * 4294967296) | 0; }
    while (K.length < 64) {
      for (i = 2; i * i <= n && n % i; i++);
      if (i * i > n) {
        if (H.length < 8) H.push(fraction(Math.sqrt(n)));
        K.push(fraction(Math.pow(n, 1 / 3)));
      }
      n++;
    }
    var size = bytes.length, padded = new Uint8Array(((size + 8 >> 6) + 1) * 64), view = new DataView(padded.buffer), w = new Int32Array(64);
    padded.set(bytes);
    padded[size] = 128;
    view.setUint32(padded.length - 8, Math.floor(size / 536870912));
    view.setUint32(padded.length - 4, size << 3);
    function rot(x, by) { return x >>> by | x << 32 - by; }
    for (var at = 0; at < padded.length; at += 64) {
      var s = H.slice();
      for (i = 0; i < 64; i++) {
        if (i < 16) w[i] = view.getInt32(at + i * 4);
        else {
          var a = w[i - 15], b = w[i - 2];
          w[i] = w[i - 16] + (rot(a, 7) ^ rot(a, 18) ^ a >>> 3) + w[i - 7] + (rot(b, 17) ^ rot(b, 19) ^ b >>> 10);
        }
        var t1 = s[7] + (rot(s[4], 6) ^ rot(s[4], 11) ^ rot(s[4], 25)) + (s[4] & s[5] ^ ~s[4] & s[6]) + K[i] + w[i] | 0;
        var t2 = (rot(s[0], 2) ^ rot(s[0], 13) ^ rot(s[0], 22)) + (s[0] & s[1] ^ s[0] & s[2] ^ s[1] & s[2]) | 0;
        s = [t1 + t2 | 0, s[0], s[1], s[2], s[3] + t1 | 0, s[4], s[5], s[6]];
      }
      for (i = 0; i < 8; i++) H[i] = H[i] + s[i] | 0;
    }
    return H.map(function (x) { return ('0000000' + (x >>> 0).toString(16)).slice(-8); }).join('');
  }

  if (failed) return;
  window.addEventListener('load', function () { if (!trial) setTimeout(function () { Boot.check(); }, 3000); });
  // Nowy kod, który narysował ekran i nie zgłosił błędu, zostaje; poprzedni nie jest już potrzebny.
  if (trial) setTimeout(function () {
    if (failed) return;
    if (!document.querySelector('#app .screen')) return fallBack();
    if (state.good) { try { write('code.' + state.good, null); } catch (e) { /* nic */ } }
    if (state.next === running) delete state.next;
    state.good = running;
    delete state.tries;
    save();
    Boot.healthy = true;
    Boot.check();
  }, HEALTHY_AFTER);
  // Sprawdzony kod też może przestać ruszać; bez tego zostałby czarny ekran na zawsze.
  else if (running) setTimeout(function () { if (!document.getElementById('app').firstChild) fallBack(); }, HEALTHY_AFTER);
})();
