(function () {
  var LOCK_AFTER = 5 * 60 * 1000;
  var leftAt = 0;
  try {
    ['MediaPlayPause', 'MediaPlay', 'MediaPause', 'MediaStop', 'MediaFastForward', 'MediaRewind'].forEach(function (k) {
      window.tizen.tvinputdevice.registerKey(k);
    });
  } catch (e) { /* przeglądarka */ }

  function exit() {
    if (WEB) return;
    if (window.PalmSystem) {
      // LG webOS: od 6.0 telewizor pyta o wyjście, starszy pokazuje ekran główny. Tego wymaga LG Content Store.
      if (window.PalmSystem.platformBack) window.PalmSystem.platformBack(); else window.close();
      return;
    }
    try { window.tizen.application.getCurrentApplication().exit(); } catch (e) { /* przeglądarka */ }
  }
  // Każda zmiana ekranu zamyka odtwarzacz.
  var draw = window.render;
  window.render = function () { if (Player) Player.close(); HeroTrailer.stop(); Pointer.reset(); draw(); };
  Nav.changed = HeroTrailer.update;

  document.addEventListener('keydown', function (e) {
    // Na pilocie LG „Wstecz” ma inny kod niż na Samsungu.
    var code = e.keyCode === KEYS.LG_BACK ? KEYS.BACK : e.keyCode;
    if (WEB && WEB.key(e)) return;
    var current = Nav.current;
    var typing = current && current.tagName === 'INPUT' && document.activeElement === current;
    if (typing && code === KEYS.BACK && !keyboardOpen) { current.blur(); typing = false; }

    if (Modal.digit && code >= 48 && code <= 57) { Modal.digit(String(code - 48)); e.preventDefault(); return; }
    if (Modal.digit && code >= 96 && code <= 105) { Modal.digit(String(code - 96)); e.preventDefault(); return; }
    if (code === KEYS.IME_CANCEL) { if (current) current.blur(); return; }
    if (code === KEYS.IME_DONE || (code === KEYS.OK && typing)) {
      // „Gotowe” na klawiaturze ekranowej.
      current.blur();
      if (current.submit) current.submit();
      e.preventDefault();
      return;
    }
    if (typing && (code === KEYS.LEFT || code === KEYS.RIGHT || code === KEYS.BACKSPACE)) return;
    if (Pointer.swallow(code)) { e.preventDefault(); return; }
    if (Player && !Modal.close && Player.key(code)) { e.preventDefault(); return; }

    var dir = code === KEYS.LEFT ? 'left' : code === KEYS.RIGHT ? 'right' : code === KEYS.UP ? 'up' : code === KEYS.DOWN ? 'down' : null;
    if (dir) { Nav.move(dir); e.preventDefault(); return; }
    if (code === KEYS.OK) {
      e.preventDefault();
      Nav.ensure();
      if (Nav.current) {
        if (Nav.current.tagName === 'INPUT') Nav.current.focus(); else Nav.current.click();
      }
      return;
    }
    if (code === KEYS.BACK || code === KEYS.ESC) {
      e.preventDefault();
      if (Modal.close) Modal.close();
      else if (!back()) exit();
    }
  });

  // Po dłuższej przerwie profil z PIN-em wraca do ekranu wyboru.
  document.addEventListener('visibilitychange', function () {
    if (document.hidden) {
      HeroTrailer.stop();
      leftAt = Date.now();
      if (Player && !WEB) Player.suspend();
    } else if (!(WEB && Player) && App.profile && App.profile.pin && Date.now() - leftAt > LOCK_AFTER) {
      App.profile = App.api = null;
      reset('profiles');
    } else if (Player) {
      Player.restore();
    }
  });

  // Klawiatura ekranowa LG: dopóki jest otwarta, „Wstecz” zamyka tylko ją.
  var keyboardOpen = false;
  document.addEventListener('keyboardStateChange', function (e) { keyboardOpen = !!(e.detail && e.detail.visibility); });
  if (!WEB) Saver.start();
  Pointer.start(function () { return keyboardOpen; });

  if (WEB) WEB.start();
  else if (profiles().length) reset('profiles'); else reset('login', {});
})();
