// Pilot Magic (LG) działa jak mysz: najechanie zaznacza, kółko przewija, a w odtwarzaczu można klikać po pasku.
var Pointer = (function () {
  var WHEEL_STEP = 220;
  var x = null, y = null, row = null, arrows = null, okAt = 0, downAt = 0;

  function player() { return Player && !Modal.close ? Player : null; }
  function hideArrows() {
    row = null;
    if (arrows) arrows.forEach(function (a) { a.style.display = 'none'; });
  }
  // Strzałki przy brzegach rzędu, który nie mieści się na ekranie.
  function showArrows(target) {
    if (target.closest('.arrow')) return;
    var found = target.closest('.row');
    if (!found || found.scrollWidth <= found.clientWidth + 2 || !Nav.scope().contains(found)) { hideArrows(); return; }
    row = found;
    var r = row.getBoundingClientRect();
    arrows[0].style.left = r.left + 'px';
    arrows[1].style.left = (r.right - 70) + 'px';
    arrows.forEach(function (a) { a.style.display = 'block'; a.style.top = (r.top + r.height / 2 - 60) + 'px'; });
  }
  function move(e) {
    // Zdarzenie bez ruchu (treść przesunęła się pod kursorem) nie zabiera zaznaczenia.
    if (e.clientX === x && e.clientY === y || WEB && WEB.touched()) return;
    x = e.clientX; y = e.clientY;
    if (player()) { Player.pointer('move', e); }
    var el = e.target.closest('.f');
    var typing = document.activeElement && document.activeElement.tagName === 'INPUT';
    if (el && el !== Nav.current && el.tagName !== 'INPUT' && !typing && Nav.scope().contains(el)) Nav.focus(el, true);
    showArrows(e.target);
  }
  function wheel(e) {
    var delta = e.deltaY || e.deltaX || -e.wheelDelta || 0;
    if (!delta) return;
    e.preventDefault();
    var sign = delta > 0 ? 1 : -1;
    if (player()) { Player.wheel(-sign); return; }
    var box = e.target.closest('.scroll') || Nav.scope().querySelector('.scroll');
    var line = e.target.closest('.row');
    var vertical = box && box.scrollHeight > box.clientHeight;
    if (vertical && !e.deltaX) box.scrollTop += sign * WHEEL_STEP;
    else if (line) line.scrollLeft += sign * WHEEL_STEP;
    hideArrows();
  }
  function click(e) {
    // Ten sam przycisk OK przyszedł już jako klawisz: drugi raz nie klikamy.
    if (downAt && Date.now() - okAt < 350 && downAt >= okAt - 50) { e.stopPropagation(); e.preventDefault(); return; }
    var el = e.target.closest('.f');
    if (downAt && el && Nav.scope().contains(el)) Nav.focus(el, true);
    if (player() && Date.now() - okAt >= 350) Player.pointer('click', e);
  }

  return {
    start: function () {
      arrows = [-1, 1].map(function (dir) {
        var a = document.createElement('div');
        a.className = 'arrow ' + (dir < 0 ? 'left' : 'right');
        a.textContent = dir < 0 ? '\u2039' : '\u203a';
        a.addEventListener('click', function () { if (row) row.scrollLeft += dir * row.clientWidth * 0.8; });
        document.body.appendChild(a);
        return a;
      });
      document.addEventListener('mousemove', move);
      if (!WEB) document.addEventListener('wheel', wheel); // przeglądarka przewija sama
      document.addEventListener('mousedown', function (e) { downAt = Date.now(); if (player()) Player.pointer('down', e); });
      document.addEventListener('mouseup', function (e) { if (player()) Player.pointer('up', e); });
      document.addEventListener('click', click, true);
      // LG zgłasza schowanie kursora.
      document.addEventListener('cursorStateChange', function (e) { if (e.detail && !e.detail.visibility) hideArrows(); });
    },
    reset: hideArrows,
    // Wywoływane dla klawiszy; true, gdy to powtórka kliknięcia, które właśnie obsłużyliśmy.
    swallow: function (code) {
      if (code !== KEYS.OK) { if (code === KEYS.LEFT || code === KEYS.RIGHT || code === KEYS.UP || code === KEYS.DOWN) hideArrows(); return false; }
      if (Date.now() - downAt < 350) return true;
      okAt = Date.now();
      return false;
    }
  };
})();
