// Wygaszacz: po dłuższej bezczynności tła z filmów i seriali. Nigdy w czasie odtwarzania.
var Saver = (function () {
  var DELAY = 2 * 60 * 1000, SLIDE = 12000;
  var timer = null, slideTimer = null, el = null, items = [], index = 0, x = null, y = null, swallowUntil = 0;

  function delay() { return window.SAVER_DELAY || DELAY; }
  function busy() { return (Player && Player.playing()) || document.hidden; }
  function arm() {
    clearTimeout(timer);
    timer = setTimeout(function () {
      if (busy() || settings().saver === false) arm(); else show();
    }, delay());
  }
  function clock() {
    var now = new Date();
    return now.getHours() + ':' + ('0' + now.getMinutes()).slice(-2);
  }
  function next() {
    if (!el) return;
    el.querySelector('time').textContent = clock();
    var item = items.length ? items[index % items.length] : null;
    var url = item && App.api && App.api.backdrop(item);
    // Napis i zegar wędrują, żeby nic nie świeciło stale w jednym miejscu.
    el.querySelector('.caption').className = 'caption spot' + (index % 4);
    index++;
    if (url) {
      var img = new Image();
      img.onload = function () {
        if (!el) return;
        var old = el.querySelectorAll('img');
        img.alt = '';
        el.insertBefore(img, el.firstChild);
        el.querySelector('h2').textContent = item.Name;
        el.querySelector('p').textContent = item.ProductionYear || '';
        for (var i = 0; i < old.length; i++) old[i].className = 'old';
        setTimeout(function () { for (var j = 0; j < old.length; j++) if (old[j].parentNode) old[j].parentNode.removeChild(old[j]); }, 1600);
      };
      img.src = url;
    }
    slideTimer = setTimeout(next, SLIDE);
  }
  function show() {
    if (el) return;
    HeroTrailer.stop();
    el = h('<div class="saver"><div class="caption"><h2></h2><p></p><time></time></div></div>');
    document.body.appendChild(el);
    items = [];
    index = 0;
    var mine = el;
    // Bez zalogowanego profilu nie pokazujemy zbiorów: tylko logo i zegar.
    if (!App.api) { el.querySelector('h2').textContent = 'KINORA'; next(); return; }
    App.api.items('Items', { recursive: true, includeItemTypes: 'Movie,Series', sortBy: 'Random', imageTypes: 'Backdrop', limit: 30 })
      .catch(function () { return []; })
      .then(function (list) {
        if (el !== mine) return;
        items = list;
        if (!list.length) el.querySelector('h2').textContent = 'KINORA';
        next();
      });
  }
  function hide() {
    if (!el) return;
    clearTimeout(slideTimer);
    document.body.removeChild(el);
    el = null;
    if (Nav.changed && Nav.current) Nav.changed(Nav.current);
  }
  // Każde dotknięcie pilota: liczymy czas od nowa. Gdy wygaszacz widać, tylko go zamyka.
  function input(e) {
    if (e.type === 'mousemove') {
      if (e.clientX === x && e.clientY === y) return;
      x = e.clientX; y = e.clientY;
    }
    arm();
    if (el) {
      hide();
      swallowUntil = Date.now() + (e.type === 'mousemove' ? 0 : 600);
    } else if (Date.now() >= swallowUntil || e.type === 'keydown') return;
    e.stopPropagation();
    e.preventDefault();
  }

  return {
    start: function () {
      ['keydown', 'mousemove', 'mousedown', 'mouseup', 'click', 'wheel'].forEach(function (type) { window.addEventListener(type, input, true); });
      document.addEventListener('visibilitychange', function () { hide(); arm(); });
      arm();
    },
    poke: function () { hide(); arm(); }
  };
})();
