// Pilot: fokus przeskakuje do najbliższego elementu .f w danym kierunku.
var KEYS = { LEFT: 37, UP: 38, RIGHT: 39, DOWN: 40, OK: 13, BACK: 10009, LG_BACK: 461, ESC: 27, BACKSPACE: 8, IME_DONE: 65376, IME_CANCEL: 65385,
  PLAY_PAUSE: 10252, PLAY: 415, PAUSE: 19, STOP: 413, FF: 417, RW: 412 };

var Nav = {
  current: null,
  scope: function () {
    var modal = document.getElementById('modal');
    return modal.firstChild ? modal : document.getElementById('app');
  },
  list: function () {
    return [].slice.call(Nav.scope().querySelectorAll('.f')).filter(function (e) { return e.offsetParent !== null || e.getClientRects().length; });
  },
  // quiet: zaznaczenie kursorem, bez przewijania ekranu pod kursorem.
  focus: function (el, quiet) {
    if (!el) return;
    if (Nav.current) Nav.current.classList.remove('focus');
    Nav.current = el;
    el.classList.add('focus');
    if (el.tagName !== 'INPUT' && document.activeElement) document.activeElement.blur();
    if (el.tagName === 'INPUT') el.focus();
    if (!quiet) Nav.reveal(el);
    if (Nav.changed) Nav.changed(el);
    var top = !quiet && el.closest('[data-top]');
    if (top) top.closest('.scroll').scrollTop = 0;
  },
  // scrollIntoView z „nearest” jest dopiero od Chrome 61, a Tizen 4.0 ma Chrome 56.
  reveal: function (el) {
    var margin = 24;
    for (var box = el.parentElement; box; box = box.parentElement) {
      var vertical = box.classList.contains('scroll'), horizontal = box.classList.contains('row');
      if (!vertical && !horizontal) continue;
      var r = el.getBoundingClientRect(), c = box.getBoundingClientRect();
      if (vertical) {
        if (r.top < c.top + margin) box.scrollTop -= c.top + margin - r.top;
        else if (r.bottom > c.bottom - margin) box.scrollTop += r.bottom - c.bottom + margin;
      } else if (r.left < c.left + 50) box.scrollLeft -= c.left + 50 - r.left;
      else if (r.right > c.right - 50) box.scrollLeft += r.right - c.right + 50;
    }
  },
  first: function () {
    var scope = Nav.scope();
    Nav.focus(scope.querySelector('.f[data-first]') || Nav.list()[0]);
  },
  ensure: function () {
    if (!Nav.current || !Nav.scope().contains(Nav.current)) Nav.first();
  },
  move: function (dir) {
    Nav.ensure();
    if (!Nav.current) return;
    var from = Nav.current.getBoundingClientRect();
    var horizontal = dir === 'left' || dir === 'right';
    var sign = dir === 'left' || dir === 'up' ? -1 : 1;
    var best = null, bestScore = Infinity;
    var list = Nav.list(), row = horizontal && Nav.current.closest('.row');
    // Najpierw ten sam rząd: przewinięte kafelki leżą dalej niż menu boczne, więc menu by wygrywało.
    var rowNext = row && list.filter(function (el) {
      var r = el.getBoundingClientRect();
      return el !== Nav.current && row.contains(el) && (r.left + r.width / 2 - from.left - from.width / 2) * sign > 4;
    });
    if (rowNext && rowNext.length) list = rowNext;
    list.forEach(function (el) {
      if (el === Nav.current) return;
      // Góra i dół nie przeskakują między menu bocznym a treścią.
      if (!horizontal && !el.closest('.rail') !== !Nav.current.closest('.rail')) return;
      var r = el.getBoundingClientRect();
      var dx = (r.left + r.width / 2) - (from.left + from.width / 2);
      var dy = (r.top + r.height / 2) - (from.top + from.height / 2);
      var main = (horizontal ? dx : dy) * sign;
      var gap = horizontal ? Math.max(0, r.top - from.bottom, from.top - r.bottom) : Math.max(0, r.left - from.right, from.left - r.right);
      // Musi leżeć w wybranym kierunku; w bok tylko w tym samym rzędzie albo po sąsiedzku.
      if (main <= 4) return;
      if (horizontal && gap > 0 && !el.closest('.rail') && !Nav.current.closest('.rail')) return;
      var side = Math.abs(horizontal ? dy : dx);
      var score = horizontal ? main + gap * 4 + side : main * 3 + gap * 2 + side * 0.3;
      if (score < bestScore) { bestScore = score; best = el; }
    });
    // Wejście do menu bocznego zaczyna się od bieżącej zakładki.
    if (best && best.closest('.rail') && !Nav.current.closest('.rail')) best = Nav.scope().querySelector('.tab.active') || best;
    Nav.focus(best);
  }
};
