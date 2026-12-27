// Kinora w przeglądarce: to, czego nie ma w wersji na telewizory. Reszta kodu jest wspólna (katalog tizen/).
window.WEB = (function () {
  var ua = navigator.userAgent;
  var apple = /iPhone|iPad|iPod/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1);
  var safari = apple || (/Safari\//.test(ua) && !/Chrome|Chromium|Edg|Android/.test(ua));
  var chromium = /Chrome\/|Chromium\//.test(ua);
  var video = null, hls = null, touchAt = 0, guard = false, skip = 0, sliding = false;

  function can(type) {
    if (window.MediaSource && MediaSource.isTypeSupported(type)) return true;
    return !!document.createElement('video').canPlayType(type);
  }
  function device() {
    var system = /iPhone/.test(ua) ? 'iPhone' : apple ? 'iPad' : /Android/.test(ua) ? 'Android' : /Windows/.test(ua) ? 'Windows' : /Mac/.test(ua) ? 'Mac' : 'Linux';
    var browser = /Edg\//.test(ua) ? 'Edge' : /Firefox\/|FxiOS/.test(ua) ? 'Firefox' : /Chrome\/|CriOS/.test(ua) ? 'Chrome' : 'Safari';
    return browser + ', ' + system;
  }

  // ---------- co przeglądarka zagra sama ----------
  function codec(v) { return String(v || '').toLowerCase(); }
  function eightBit(v) { return !v.BitDepth || v.BitDepth <= 8; }
  function hears(name) {
    var c = codec(name);
    if (!c || c === 'aac' || c === 'mp3') return true;
    if (c === 'ac3') return can('audio/mp4; codecs="ac-3"');
    if (c === 'eac3') return can('audio/mp4; codecs="ec-3"');
    if (c === 'flac') return can('audio/mp4; codecs="flac"');
    if (c === 'opus') return can('audio/mp4; codecs="opus"') || can('audio/webm; codecs="opus"');
    if (c === 'vorbis') return can('audio/webm; codecs="vorbis"');
    return false; // DTS, TrueHD i inne
  }
  function sees(v, container) {
    if (!v) return true;
    var c = codec(v.Codec), box = codec(container);
    var boxOk = /mp4|m4v|mov/.test(box) || (/mkv|matroska/.test(box) && chromium) || (/webm/.test(box) && can('video/webm; codecs="vp9"'));
    if (!boxOk) return false;
    if (c === 'h264') return eightBit(v);
    if (c === 'hevc') return can(eightBit(v) ? 'video/mp4; codecs="hvc1.1.6.L120.90"' : 'video/mp4; codecs="hvc1.2.4.L150.B0"');
    if (c === 'av1') return can('video/mp4; codecs="av01.0.08M.10"');
    if (c === 'vp9') return can('video/webm; codecs="vp9"');
    if (c === 'vp8') return can('video/webm; codecs="vp8"');
    return false;
  }
  function copies(v) { return !!v && codec(v.Codec) === 'h264' && eightBit(v); }

  // ---------- „Wstecz” przeglądarki ----------
  // Jeden dodatkowy wpis w historii, dopóki jest dokąd wracać w aplikacji.
  function deeper() { return App.stack.length > 1 || !!Modal.close; }
  function sync() {
    if (deeper() && !guard) { guard = true; history.pushState({ kinora: 1 }, ''); }
    else if (!deeper() && guard) { guard = false; skip++; history.back(); }
  }
  window.addEventListener('popstate', function () {
    if (skip) { skip--; return; }
    guard = false;
    if (Modal.close) Modal.close(); else back();
    sync();
  });

  // ---------- pełny ekran ----------
  function canFull() { return !!(document.fullscreenEnabled || document.webkitFullscreenEnabled); }
  function full() {
    var root = document.documentElement;
    if (document.fullscreenElement || document.webkitFullscreenElement) (document.exitFullscreen || document.webkitExitFullscreen).call(document);
    else (root.requestFullscreen || root.webkitRequestFullscreen).call(root);
  }

  // ---------- dotyk ----------
  var from = null;
  function touch(e) {
    touchAt = Date.now();
    document.documentElement.classList.remove('keys');
    if (!Player || !e.target.closest) return;
    var t = e.changedTouches[0], type = e.type === 'touchstart' ? 'down' : e.type === 'touchmove' ? 'move' : 'up';
    if (type === 'down') from = { x: t.clientX, y: t.clientY, many: e.touches.length > 1 };
    if (sliding || e.target.closest('.player .bar')) {
      sliding = type !== 'up';
      Player.pointer(type, { target: e.target, clientX: t.clientX });
      if (e.cancelable) e.preventDefault();
    } else if (type === 'up' && from && !from.many && Math.abs(t.clientX - from.x) + Math.abs(t.clientY - from.y) < 20 && e.target.closest('.player') && !e.target.closest('.osd:not(.hidden), .osd-top, .web-back, .center')) {
      // Safari nie zgłasza kliknięcia w samym filmie, więc dotknięcie obsługujemy sami.
      if (e.cancelable) e.preventDefault();
      Player.pointer('click', { target: document.querySelector('.player'), clientX: t.clientX });
    }
  }

  return {
    server: location.origin,
    device: device, hears: hears, sees: sees, copies: copies, canFull: canFull, full: full,
    touched: function () { return Date.now() - touchAt < 900; },
    // Jeden element na cały czas: iPhone pozwala grać z dźwiękiem tylko temu, który „widział” dotknięcie.
    video: function () {
      if (!video) { video = document.createElement('video'); video.setAttribute('playsinline', ''); }
      return video;
    },
    play: function (v, blocked) {
      var p = v.play();
      if (p) p.catch(function (e) { if (e && e.name === 'NotAllowedError') blocked(); });
    },
    attach: function (v, url, at, failed) {
      if (!/\.m3u8(\?|$)/.test(url) || (safari && v.canPlayType('application/vnd.apple.mpegurl')) || !window.Hls || !Hls.isSupported()) { v.src = url; return; }
      var tries = 0;
      // Serwer przygotowuje kolejne kawałki filmu na bieżąco, więc pierwszy może przyjść po kilkunastu sekundach.
      hls = new Hls({ startPosition: at, maxBufferLength: 30, fragLoadPolicy: { default: { maxTimeToFirstByteMs: 60000, maxLoadTimeMs: 120000, timeoutRetry: { maxNumRetry: 2, retryDelayMs: 0, maxRetryDelayMs: 0 }, errorRetry: { maxNumRetry: 4, retryDelayMs: 1000, maxRetryDelayMs: 8000 } } } });
      hls.on(Hls.Events.ERROR, function (_, data) {
        if (!data.fatal) return;
        if (data.type === Hls.ErrorTypes.MEDIA_ERROR && tries++ < 2) hls.recoverMediaError(); else failed();
      });
      hls.loadSource(url);
      hls.attachMedia(v);
    },
    detach: function () { if (hls) { hls.destroy(); hls = null; } },
    // Klawiatura komputera. Zwraca true, gdy klawisz zostaje dla przeglądarki albo jest już obsłużony.
    key: function (e) {
      if (e.ctrlKey || e.metaKey || e.altKey) return true;
      if (e.keyCode === 9) { document.documentElement.classList.add('keys'); return true; }
      if (e.target.tagName === 'INPUT') return false;
      document.documentElement.classList.add('keys');
      if (!Player || Modal.close) return false;
      if (e.key === ' ') { e.preventDefault(); Player.key(KEYS.PLAY_PAUSE); return true; }
      if (e.key === 'f' && canFull()) { full(); return true; }
      return false;
    },
    start: function () {
      var draw = window.render;
      window.render = function () {
        draw();
        var screen = document.querySelector('#app > .screen');
        if (App.stack.length > 1 && !screen.querySelector('.rail')) {
          var b = add(screen, h('<button class="web-back" tabindex="-1">' + '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M15 5l-7 7 7 7"/></svg></button>'));
          b.setAttribute('aria-label', T('Wstecz'));
          on(b, back);
        }
        if (App.profile) try { sessionStorage.setItem('kinora.who', App.profile.userId); } catch (e) { /* tryb prywatny */ }
        sync();
      };
      new MutationObserver(sync).observe(document.getElementById('modal'), { childList: true });
      ['touchstart', 'touchmove', 'touchend'].forEach(function (type) { document.addEventListener(type, touch, { passive: false }); });
      // Tab przesuwa też nasze zaznaczenie.
      document.addEventListener('focusin', function (e) {
        var el = e.target.closest('.f');
        if (el && el !== Nav.current && Nav.scope().contains(el)) Nav.focus(el, true);
      });
      document.addEventListener('dblclick', function (e) { if (Player && canFull() && !WEB.touched() && !e.target.closest('.osd, .osd-top, .web-back')) full(); });
      var bless = function () { if (!Player) WEB.video().load(); document.removeEventListener('click', bless, true); };
      document.addEventListener('click', bless, true);

      // Odświeżenie strony nie pyta drugi raz „Kto ogląda?”. PIN zawsze trzeba podać.
      var list = profiles(), who = null;
      try { who = sessionStorage.getItem('kinora.who'); } catch (e) { /* tryb prywatny */ }
      var last = list.filter(function (p) { return p.userId === who; })[0] || (list.length === 1 ? list[0] : null);
      if (last && !last.pin) enter(last); else if (list.length) reset('profiles'); else reset('login', {});
    }
  };
})();
