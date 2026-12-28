// Ekrany aplikacji. Każdy to funkcja (el, params) wypełniająca #app.
var App = { stack: [], profile: null, session: null, api: null, memory: {} };

function esc(s) {
  return String(s === null || s === undefined ? '' : s).replace(/[&<>"']/g, function (c) {
    return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
  });
}
function h(html) { var t = document.createElement('template'); t.innerHTML = html.trim(); return t.content.firstChild; }
function on(el, fn) { el.addEventListener('click', fn); return el; }
function add(parent, child) { parent.appendChild(child); return child; }
function btn(label, fn, cls, first) {
  return on(h('<button class="f btn ' + (cls || '') + '"' + (first ? ' data-first' : '') + '>' + esc(label) + '</button>'), fn);
}
var LOGO = '<svg class="logo" viewBox="0 0 100 84"><path fill="#23867f" d="M18 0H42L22 84H0z"/><path fill="#7fd6c9" d="M68 0H100L55 42 30 46z"/><path fill="#2f9c93" d="M30 46L55 40 90 84H58z"/></svg>';
function svg(body) {
  return '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">' + body + '</svg>';
}
// Ikony rysowane, bo czcionki telewizorów nie mają części znaków.
var STAR = '<path d="M12 3l2.7 5.6 6.1.8-4.5 4.3 1.1 6.1L12 16.9 6.6 19.8l1.1-6.1-4.5-4.3 6.1-.8z"/>';
var ICONS = {
  home: svg('<path d="M3 11l9-8 9 8M5 9.5V21h5v-6h4v6h5V9.5"/>'),
  search: svg('<circle cx="11" cy="11" r="7"/><path d="M16.5 16.5L21 21"/>'),
  library: svg('<rect x="3" y="4" width="18" height="16" rx="2"/><path d="M8 4v16M16 4v16M3 12h5M16 12h5"/>'),
  star: svg(STAR),
  settings: svg('<circle cx="12" cy="12" r="3"/><circle cx="12" cy="12" r="7"/><path d="M12 2v3M12 19v3M2 12h3M19 12h3M4.9 4.9L7 7M17 17l2.1 2.1M19.1 4.9L17 7M7 17l-2.1 2.1"/>'),
  play: svg('<path fill="currentColor" d="M7 4l13 8-13 8z"/>'),
  pause: svg('<path stroke-width="4" d="M8 5v14M16 5v14"/>'),
  restart: svg('<path d="M4 12a8 8 0 1 0 3-6.2M4 3v5h5"/>'),
  check: svg('<path d="M4 12.5l5 5L20 6.5"/>'),
  boxOn: svg('<rect x="3" y="3" width="18" height="18" rx="3"/><path d="M7 12.5l3.5 3.5L17 9"/>'),
  boxOff: svg('<rect x="3" y="3" width="18" height="18" rx="3"/>'),
  lock: svg('<rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/>'),
  erase: svg('<path d="M8 5h13v14H8l-6-7zM11.5 9.5l5 5M16.5 9.5l-5 5"/>'),
  close: svg('<path d="M5 5l14 14M19 5L5 19"/>')
};
function label(element, icon, text) { element.innerHTML = ICONS[icon] + '<span>' + esc(text) + '</span>'; return element; }
var BRAND = '<div class="brand">' + LOGO + '<span>KINORA</span></div>';

function profiles() { return store.get('profiles', []); }
function saveProfile(p) {
  var list = profiles(), i = list.findIndex(function (x) { return x.server === p.server && x.userId === p.userId; });
  if (i >= 0) list[i] = p; else list.push(p);
  store.set('profiles', list);
}
function removeProfile(p) {
  store.set('profiles', profiles().filter(function (x) { return !(x.server === p.server && x.userId === p.userId); }));
}
function settings() { return Object.assign({ language: '', audio: '', subtitles: '', autoplay: true, transcode: 'auto', trailers: 'sound', saver: true }, store.get('settings', {})); }

// ---------- nawigacja między ekranami ----------
var Screens = {};
function render() {
  var top = App.stack[App.stack.length - 1];
  var el = h('<div class="screen"></div>');
  var app = document.getElementById('app');
  app.innerHTML = '';
  app.appendChild(el);
  Nav.current = null;
  Screens[top.name](el, top.params || {}, top);
  Nav.first();
}
function open(name, params) {
  var top = App.stack[App.stack.length - 1];
  if (top && Nav.current) top.focusKey = Nav.current.getAttribute('data-key');
  App.stack.push({ name: name, params: params });
  render();
}
function reset(name, params) { App.stack = [{ name: name, params: params }]; render(); }
function tab(name, params) {
  if (name === 'home') reset('home');
  else { App.stack = [{ name: 'home' }, { name: name, params: params }]; render(); }
}
function back() {
  if (App.stack.length > 1) { App.stack.pop(); render(); return true; }
  return false;
}
// Po wczytaniu danych wracamy na element, z którego wyszliśmy.
function restoreFocus(state) {
  var el = state.focusKey && document.querySelector('#app [data-key="' + state.focusKey + '"]');
  if (el) Nav.focus(el);
  else if (!Nav.current || !document.body.contains(Nav.current) || Nav.current.closest('.rail')) Nav.first();
}

function failed(el, error, retry) {
  if (error && error.status === 401 && App.profile) {
    var p = App.profile;
    removeProfile(p);
    App.profile = App.api = App.session = null;
    reset('login', { server: p.server, user: p.userName });
    return;
  }
  el.innerHTML = '<div class="center"><p>' + T('Nie można połączyć z serwerem') + '</p></div>';
  add(el.firstChild, btn(T('Spróbuj ponownie'), retry || render, 'primary'));
  Nav.first();
}
// Odpowiedź, która przyszła po zmianie ekranu, jest pomijana.
function load(el, promise, fill) {
  el.appendChild(h('<div class="spinner"></div>'));
  promise.then(function (data) {
    if (!document.body.contains(el)) return;
    el.querySelector('.spinner').remove();
    fill(data);
  }).catch(function (e) { if (document.body.contains(el)) failed(el, e); });
}

// Menu boczne + treść.
function shell(el, active) {
  var rail = add(el, h('<nav class="rail">' + LOGO + '</nav>'));
  [['home', 'home', 'Start'], ['search', 'search', 'Szukaj'], ['library', 'library', 'Biblioteka'], ['favorites', 'star', 'Moja lista'], ['settings', 'settings', 'Ustawienia']].forEach(function (t) {
    add(rail, on(h('<button class="f tab' + (t[0] === active ? ' active' : '') + '" data-key="tab-' + t[0] + '"><b>' + ICONS[t[1]] + '</b>' + T(t[2]) + '</button>'), function () { tab(t[0]); }));
  });
  return add(el, h('<main class="scroll"></main>'));
}

function card(item, wide, keyPrefix) {
  var api = App.api;
  var img = wide ? (api.backdrop(item) || api.poster(item, 600)) : api.poster(item);
  var data = item.UserData || {};
  var progress = item.RunTimeTicks && data.PlaybackPositionTicks ? Math.min(100, data.PlaybackPositionTicks * 100 / item.RunTimeTicks) : 0;
  var title = item.Type === 'Episode' ? (item.SeriesName || '') + ' · S' + (item.ParentIndexNumber || 0) + ':' + T('O') + (item.IndexNumber || 0) : item.Name;
  // Szeroki kafel ma kadr z filmu, więc tytuł musi być na nim: logo, a bez niego napis.
  var logo = wide && api.logo(item), name = '<strong>' + esc(item.SeriesName || item.Name) + '</strong>';
  var node = h('<button class="f card' + (wide ? ' wide' : '') + '" data-key="' + (keyPrefix || '') + item.Id + '">' +
    '<div class="art">' + (wide ? '' : '<i>' + esc(item.Name) + '</i>') + (img ? '<img class="pic" src="' + esc(img) + '" alt="">' : '') +
    (wide ? '<div class="shade-up"></div>' + (logo ? '<img class="title-logo" src="' + esc(logo) + '" alt="">' : name) : '') +
    (Lib.isNew(item, Date.now()) ? '<em>' + T('NOWE') + '</em>' : '') +
    (progress ? '<u><s style="width:' + progress + '%"></s></u>' : '') + '</div>' +
    '<span>' + esc(title) + '</span></button>');
  var pic = node.querySelector('.pic'), mark = node.querySelector('.title-logo');
  if (pic) pic.onerror = function () { pic.remove(); };
  if (mark) mark.onerror = function () { mark.parentNode.replaceChild(h(name), mark); };
  return on(node, function () {
    if (wide) open('player', { id: item.Id });
    else if (item.Type === 'BoxSet' || item.Type === 'Folder') open('library', { id: item.Id, name: item.Name });
    else open('detail', { id: item.Id });
  });
}
function row(parent, title, items, wide, prefix) {
  if (!items.length) return;
  var section = add(parent, h('<section><h2>' + esc(title) + '</h2><div class="row"></div></section>'));
  items.forEach(function (i) { add(section.lastChild, card(i, wide, prefix)); });
}

// ---------- logowanie ----------
Screens.login = function (el, params) {
  var server = params.server && params.server.indexOf('://') > 0 ? params.server : null;
  el.innerHTML = '<div class="aurora"></div><div class="login">' + BRAND +
    '<h1>' + (server ? T('Zaloguj się do Kinora') : T('Połącz z serwerem')) + '</h1>' +
    '<p class="muted">' + (server ? esc(server) : T('Wpisz sam adres, bez http i https')) + '</p><form></form><p class="error"></p></div>';
  var form = el.querySelector('form'), error = el.querySelector('.error'), busy = false;
  form.onsubmit = function (e) { e.preventDefault(); };
  function input(type, hint, value, first) {
    var i = add(form, h('<input class="f" type="' + type + '" placeholder="' + hint + '"' + (first ? ' data-first' : '') + ' autocapitalize="off" autocorrect="off" spellcheck="false">'));
    i.value = value || '';
    return i;
  }
  function attempt(promise) {
    busy = true;
    error.textContent = T('Łączenie…');
    promise.then(function () { busy = false; }, function (e) {
      busy = false;
      error.textContent = e.status === 401 ? T('Błędna nazwa użytkownika lub hasło') : e.status === 429 ? T('Za dużo błędnych prób. Spróbuj ponownie za 15 minut') : T('Nie można połączyć z serwerem');
    });
  }
  if (!server) {
    var address = input('text', T('np. 192.168.1.10 lub filmy.mojadomena.pl'), '', true);
    var connect = function () {
      if (busy || !address.value.trim()) return;
      attempt(findServer(address.value).then(function (found) {
        if (!found) { error.textContent = T('Pod tym adresem nie ma serwera Jellyfin'); return; }
        App.stack[App.stack.length - 1].params = { server: found };
        render();
      }));
    };
    address.submit = connect;
    add(form, btn(T('Dalej'), connect, 'primary'));
  } else {
    var user = input('text', T('Nazwa użytkownika'), params.user, true);
    var password = input('password', T('Hasło'));
    var remember = true;
    var check = add(form, btn('', function () {
      remember = !remember;
      label(check, remember ? 'boxOn' : 'boxOff', T('Zapamiętaj mnie'));
    }));
    label(check, 'boxOn', T('Zapamiętaj mnie'));
    var done = function (p) {
      if (remember) saveProfile(p); else App.session = p;
      App.profile = App.api = null;
      reset('profiles');
    };
    var login = function () {
      if (busy || !user.value.trim()) return;
      attempt(new Jellyfin(server).login(user.value.trim(), password.value).then(done));
    };
    var quick = function () {
      if (busy) return;
      // Własny identyfikator urządzenia: serwer nie może wylogować przy tym innego profilu z tego telewizora.
      var api = new Jellyfin(server, null, '', 'kod-' + Date.now());
      busy = true;
      error.textContent = T('Łączenie…');
      api.quickStart().then(function (q) {
        busy = false;
        error.textContent = '';
        codeDialog(api, q, done, function (text) { error.textContent = text; });
      }, function (e) {
        busy = false;
        error.textContent = e.status ? T('Logowanie kodem jest wyłączone na tym serwerze') : T('Nie można połączyć z serwerem');
      });
    };
    password.submit = login;
    user.submit = function () { Nav.focus(password); };
    add(form, btn(T('Zaloguj się'), login, 'primary'));
    add(form, btn(T('Zaloguj kodem'), quick));
    add(form, btn(T('Zmień serwer'), function () { App.stack[App.stack.length - 1].params = {}; render(); }));
  }
};

// ---------- logowanie kodem ----------
function codeDialog(api, q, done, failed) {
  var modal = document.getElementById('modal'), before = Nav.current, timer = null, open = true;
  modal.innerHTML = '<div class="shade"><div class="dialog pin"><h2>' + esc(T('Zaloguj kodem')) + '</h2><p class="code">' + esc(String(q.Code).replace(/^(...)(...)$/, '$1 $2')) + '</p><p class="muted">' +
    esc(T('Wpisz ten kod w panelu serwera Kinora: Urządzenia → Szybkie logowanie. W Jellyfin: profil → Quick Connect.')) + '</p></div></div>';
  function close() { open = false; clearTimeout(timer); modal.innerHTML = ''; Modal.close = null; if (before && document.body.contains(before)) Nav.focus(before); else Nav.first(); }
  add(modal.querySelector('.dialog'), btn(T('Anuluj'), close));
  Modal.close = close;
  Nav.first();
  function poll() {
    api.quickPoll(q.Secret).then(function (p) {
      if (!open) return;
      if (!p) { timer = setTimeout(poll, 3000); return; }
      close();
      done(p);
    }, function (e) {
      if (!open) return;
      // Chwilowy brak sieci nie przerywa czekania; odpowiedź serwera z błędem oznacza, że kod wygasł.
      if (!e.status) { timer = setTimeout(poll, 3000); return; }
      close();
      failed(T('Kod wygasł. Spróbuj jeszcze raz.'));
    });
  }
  timer = setTimeout(poll, 2000);
}

// ---------- PIN ----------
// onEntered zwraca false, gdy PIN jest błędny.
function pinDialog(title, onEntered, onForgot) {
  var modal = document.getElementById('modal');
  var before = Nav.current;
  var digits = '';
  modal.innerHTML = '<div class="shade"><div class="dialog pin"><h2>' + esc(title) + '</h2><div class="dots"></div><p class="error"></p><div class="pad"></div></div></div>';
  var dots = modal.querySelector('.dots'), pad = modal.querySelector('.pad'), error = modal.querySelector('.error');
  function draw() {
    dots.innerHTML = [0, 1, 2, 3].map(function (i) { return '<i' + (i < digits.length ? ' class="full"' : '') + '></i>'; }).join('');
  }
  function close() { modal.innerHTML = ''; Modal.close = Modal.digit = null; if (before && document.body.contains(before)) Nav.focus(before); else Nav.first(); }
  function press(c) {
    error.textContent = '';
    digits += c;
    draw();
    if (digits.length === 4) {
      var entered = digits;
      digits = '';
      var ok = onEntered(entered, close);
      if (ok === false && modal.firstChild) { draw(); error.textContent = T('Błędny PIN'); }
    }
  }
  '123456789 0⌫'.split('').forEach(function (c) {
    if (c === ' ') { add(pad, h('<i></i>')); return; }
    var key = add(pad, btn(c, function () { if (c === '⌫') { digits = digits.slice(0, -1); draw(); } else press(c); }, 'key', c === '1'));
    if (c === '⌫') key.innerHTML = ICONS.erase;
  });
  if (onForgot) add(modal.querySelector('.dialog'), btn(T('Nie pamiętam PIN-u'), function () { close(); onForgot(); }));
  Modal.close = close;
  Modal.digit = press;
  draw();
  Nav.first();
}
var Modal = { close: null, digit: null };

function confirmDialog(title, text, yes, action) {
  var modal = document.getElementById('modal');
  var before = Nav.current;
  modal.innerHTML = '<div class="shade"><div class="dialog"><h2>' + esc(title) + '</h2><p>' + esc(text) + '</p><div class="actions"></div></div></div>';
  function close() { modal.innerHTML = ''; Modal.close = null; if (before && document.body.contains(before)) Nav.focus(before); else Nav.first(); }
  var actions = modal.querySelector('.actions');
  add(actions, btn(yes, function () { close(); action(); }, 'primary'));
  add(actions, btn(T('Anuluj'), close, '', true));
  Modal.close = close;
  Nav.first();
}

// ---------- „Kto ogląda?” ----------
function enter(p) {
  App.profile = p;
  App.api = new Jellyfin(p.server, p.token, p.userId, p.userName);
  App.memory = {};
  reset('home');
}
Screens.profiles = function (el, params) {
  var list = profiles();
  if (App.session && !list.some(function (p) { return p.userId === App.session.userId; })) list.push(App.session);
  if (!list.length) { App.stack = [{ name: 'login', params: {} }]; render(); return; }
  el.innerHTML = '<div class="aurora"></div><div class="profiles">' + BRAND + '<h1>' + T('Kto ogląda?') + '</h1><div class="who"></div><div class="actions"></div></div>';
  var who = el.querySelector('.who');
  var managing = params.managing;
  list.forEach(function (p, i) {
    var avatar = new Jellyfin(p.server).avatar(p);
    var tile = add(who, h('<button class="f person"' + (i === 0 ? ' data-first' : '') + '><div class="face c' + (i % 5) + '">' + (managing ? ICONS.close : esc(p.userName.charAt(0).toUpperCase())) +
      (avatar && !managing ? '<img src="' + esc(avatar) + '" alt="">' : '') + '</div><span>' + (p.pin ? ICONS.lock + ' ' : '') + esc(p.userName) + '</span></button>'));
    var drop = function () { removeProfile(p); if (App.session && App.session.userId === p.userId) App.session = null; render(); };
    var go = function () { if (managing) drop(); else enter(p); };
    on(tile, function () {
      if (!p.pin) { go(); return; }
      pinDialog(T('PIN profilu {0}', p.userName), function (pin, close) {
        if (Lib.pinHash(p.userId, pin) !== p.pin) return false;
        close();
        go();
      }, function () {
        confirmDialog(T('Nie pamiętam PIN-u'), T('Usunąć profil {0} z tego telewizora? Dodasz go ponownie, logując się hasłem.', p.userName), T('Usuń profil'), drop);
      });
    });
  });
  add(who, on(h('<button class="f person"><div class="face plus">+</div><span>' + T('Dodaj') + '</span></button>'), function () {
    open('login', { server: list[list.length - 1].server });
  }));
  add(el.querySelector('.actions'), btn(managing ? T('Gotowe') : T('Zarządzaj profilami'), function () {
    App.stack[App.stack.length - 1].params = { managing: !managing };
    render();
  }));
};

// ---------- start ----------
Screens.home = function (el, params, state) {
  var api = App.api, main = shell(el, 'home');
  var data = App.memory.home && Date.now() - App.memory.home.at < 30000 ? Promise.resolve(App.memory.home.data) :
    api.views().then(function (views) {
      return Promise.all([api.featured(), api.latest(), api.resume(), api.nextUp()].concat(views.map(function (v) { return api.latest(v.Id); }))).then(function (r) {
        var d = { views: views, featured: r[0], recent: r[1], resume: r[2], next: r[3], byView: r.slice(4) };
        App.memory.home = { at: Date.now(), data: d };
        return d;
      });
    });
  load(main, data, function (d) {
    var hero = d.featured[state.hero || 0] || d.featured[0];
    if (hero) {
      var box = add(main, h('<div class="hero" data-top></div>'));
      var timer = null;
      // Baner sam się przesuwa; czeka, gdy gra zwiastun albo otwarty jest odtwarzacz.
      var advance = function () {
        if (!document.body.contains(box)) return;
        if (HeroTrailer.node || document.querySelector('.player')) { schedule(); return; }
        var focused = box.querySelector('.f.focus');
        var key = focused && focused.getAttribute('data-key');
        state.hero = (state.hero + 1) % d.featured.length;
        paint(d.featured[state.hero]);
        if (key) Nav.focus(box.querySelector('[data-key="' + key + '"]'));
      };
      var schedule = function () {
        clearTimeout(timer);
        // Dłużej niż 10 s do startu zwiastuna, żeby zdążył ruszyć.
        if (d.featured.length > 1) timer = setTimeout(advance, window.HERO_DELAY || 16000);
      };
      var paint = function (item) {
        state.hero = d.featured.indexOf(item);
        schedule();
        var logo = api.logo(item);
        var facts = (item.Genres || []).slice(0, 2).concat([item.ProductionYear, item.Type !== 'Series' && item.RunTimeTicks ? Lib.formatDuration(item.RunTimeTicks) : null]).filter(Boolean);
        box.innerHTML = '<img class="bg" src="' + esc(api.backdrop(item) || '') + '" alt=""><div class="fade"></div><div class="info">' +
          (logo ? '<img class="title-logo" src="' + esc(logo) + '" alt="">' : '<h1>' + esc(item.Name) + '</h1>') +
          '<p class="muted">' + esc(facts.join('  •  ')) + '</p><p class="overview">' + esc(item.Overview || '') + '</p><div class="actions"></div></div>';
        box.trailerItem = item;
        var actions = box.querySelector('.actions');
        var play = add(actions, btn('', function () {
          open(item.Type === 'Series' ? 'detail' : 'player', { id: item.Id });
        }, 'primary', true));
        label(play, 'play', T('Oglądaj teraz'));
        play.setAttribute('data-key', 'hero');
        add(actions, btn(T('Szczegóły'), function () { open('detail', { id: item.Id }); })).setAttribute('data-key', 'hero-info');
        if (d.featured.length > 1) add(actions, btn('›', function () {
          state.hero = (d.featured.indexOf(item) + 1) % d.featured.length;
          paint(d.featured[state.hero]);
          Nav.focus(box.querySelector('[data-key="hero-next"]'));
        })).setAttribute('data-key', 'hero-next');
      };
      paint(hero);
    }
    var tiles = add(main, h('<div class="row tiles"></div>'));
    d.views.forEach(function (v) {
      add(tiles, on(h('<button class="f tile" data-key="view-' + v.Id + '">' + esc(v.Name) + '</button>'), function () {
        open('library', { id: v.Id, name: v.Name, type: v.CollectionType });
      }));
    });
    row(main, T('Kontynuuj oglądanie'), d.resume, true, 'resume-');
    row(main, T('Ostatnio dodane'), d.recent, false, 'recent-');
    row(main, T('Następne odcinki'), d.next, false, 'next-');
    d.views.forEach(function (v, i) { row(main, T('Ostatnio dodane: {0}', v.Name), d.byView[i], false, v.Id + '-'); });
    restoreFocus(state);
  });
};

// ---------- biblioteka ----------
var SORTS = [
  { label: 'A–Z', by: 'SortName', order: 'Ascending' },
  { label: 'Ostatnio dodane', by: 'DateCreated', order: 'Descending' },
  { label: 'Od najnowszych', by: 'PremiereDate,SortName', order: 'Descending' },
  { label: 'Ocena', by: 'CommunityRating,SortName', order: 'Descending' }
];
var FILTERS = [['Wszystko', null], ['Nieobejrzane', 'IsUnplayed'], ['Rozpoczęte', 'IsResumable'], ['Ulubione', 'IsFavorite']];

Screens.library = function (el, params, state) {
  var api = App.api, main = shell(el, 'library');
  state.sort = state.sort || 0;
  state.filter = state.filter || 0;
  main.innerHTML = '<header data-top><h1>' + esc(params.name || T('Biblioteka')) + '</h1><p class="muted count"></p><div class="actions libs"></div><div class="actions tools"></div></header><div class="grid"></div>';
  var grid = main.querySelector('.grid'), count = main.querySelector('.count');
  api.views().then(function (views) {
    var libs = main.querySelector('.libs');
    [{ Id: null, Name: T('Wszystko') }].concat(views).forEach(function (v) {
      add(libs, btn(v.Name, function () {
        App.stack[App.stack.length - 1] = { name: 'library', params: { id: v.Id, name: v.Id ? v.Name : null, type: v.CollectionType } };
        render();
      }, (params.id || null) === v.Id ? 'primary' : '')).setAttribute('data-key', 'lib-' + v.Id);
    });
  }).catch(function () {});
  var tools = main.querySelector('.tools');
  function cycle(key, length, label) {
    var b = add(tools, btn(label(), function () {
      state[key] = (state[key] + 1) % length;
      b.textContent = label();
      fill(0);
    }, '', key === 'sort'));
  }
  cycle('sort', SORTS.length, function () { return T('Sortuj: {0}', T(SORTS[state.sort].label)); });
  cycle('filter', FILTERS.length, function () { return T('Filtr: {0}', T(FILTERS[state.filter][0])); });
  var request = 0;
  function fill(start) {
    var mine = ++request;
    if (!start) grid.innerHTML = '<div class="spinner"></div>';
    api.browse(params.id, params.type, SORTS[state.sort], FILTERS[state.filter][1], start).then(function (r) {
      if (mine !== request || !document.body.contains(grid)) return;
      var spinner = grid.querySelector('.spinner, .more');
      if (spinner) spinner.remove();
      var shown = start + r.Items.length;
      count.textContent = T('Tytuły: {0}', r.TotalRecordCount);
      r.Items.forEach(function (i) { add(grid, card(i)); });
      if (!r.Items.length && !start) grid.innerHTML = '<p class="muted">' + T('Nic tu jeszcze nie ma') + '</p>';
      if (shown < r.TotalRecordCount) add(grid, btn(T('Pokaż więcej'), function () {
        var last = grid.querySelectorAll('.card');
        Nav.focus(last[last.length - 1]);
        fill(shown);
      }, 'more'));
      if (!start) restoreFocus(state);
    }).catch(function (e) { if (mine === request && document.body.contains(grid)) failed(grid, e); });
  }
  fill(0);
};

Screens.favorites = function (el, params, state) {
  var main = shell(el, 'favorites');
  main.innerHTML = '<header data-top><h1>' + T('Moja lista') + '</h1></header>';
  load(main, App.api.favorites(), function (items) {
    var grid = add(main, h('<div class="grid"></div>'));
    items.forEach(function (i) { add(grid, card(i)); });
    if (!items.length) grid.innerHTML = '<p class="muted">' + T('Nic tu jeszcze nie ma') + '</p>';
    restoreFocus(state);
  });
};

function askCard(item, changed) {
  var about = item.Overview || '', name = item.Title + (item.Year ? ' (' + item.Year + ')' : ''), img = App.api.askPoster(item);
  var status = { 'new': T('Czeka na zgodę'), accepted: T('Będzie dodany'), rejected: T('Odrzucona'), done: T('Już jest') }[item.Status];
  var node = h('<button class="f card" data-key="ask-' + (item.Series ? 's' : 'm') + item.TmdbId + '"><div class="art"><i>' + esc(item.Title) + '</i>' + (img ? '<img class="pic" src="' + esc(img) + '" alt="">' : '') +
    '<em>' + (status || T('Poproś')) + '</em></div><span>' + esc(name) + '</span></button>');
  var pic = node.querySelector('.pic');
  if (pic) pic.onerror = function () { pic.remove(); };
  // Po zmianie lista rysuje się od nowa, a fokus wraca na ten sam kafel.
  function send(promise) {
    promise.catch(function (e) { return e; }).then(function (e) {
      if (!document.body.contains(node)) return;
      if (e instanceof Error) return confirmDialog(name, e.status === 409 ? T('Nie można o to poprosić. Tytuł mógł już zostać dodany albo masz 10 próśb, które jeszcze czekają.') : T('Nie można połączyć z serwerem'), T('Rozumiem'), changed);
      App.stack[App.stack.length - 1].focusKey = node.getAttribute('data-key');
      changed();
    });
  }
  return on(node, function () {
    if (item.Status === 'done' && item.ItemId) open('detail', { id: item.ItemId });
    else if (item.Status === 'new' || item.Status === 'accepted') { if (item.Id) confirmDialog(name, T('Wycofać tę prośbę?'), T('Wycofaj'), function () { send(App.api.unask(item.Id)); }); }
    else if (!item.Status) confirmDialog(name, about.length > 300 ? about.slice(0, 300) + '…' : about, T('Poproś'), function () { send(App.api.ask(item)); });
  });
}
Screens.search = function (el, params, state) {
  var main = shell(el, 'search');
  main.innerHTML = '<header data-top><h1>' + T('Szukaj') + '</h1><input class="f search" data-first placeholder="' + T('Tytuł filmu, bajki lub serialu') + '"></header><div class="grid"></div>';
  var input = main.querySelector('input'), grid = main.querySelector('.grid'), asks = add(main, h('<div class="asks"></div>'));
  // Pod wynikami: tytuły spoza biblioteki, o które można poprosić. Bez wpisanego tekstu: własne prośby.
  function showAsks(term) {
    (term ? App.api.askable(term) : App.api.asks()).then(function (r) {
      if (state.term !== term || !document.body.contains(asks)) return;
      asks.innerHTML = '';
      if (!r.Items.length) { if (!Nav.current || !document.body.contains(Nav.current)) Nav.first(); return; }
      var section = add(asks, h('<section><h2>' + (term ? T('Nie ma w bibliotece') : T('Twoje prośby')) + '</h2><div class="grid"></div></section>'));
      r.Items.forEach(function (i) { add(section.lastChild, askCard(i, function () { showAsks(term); })); });
      if (state.focusKey && state.focusKey.indexOf('ask-') === 0) { restoreFocus(state); state.focusKey = null; }
    }).catch(function (e) { if (e.status === 401) failed(grid, e); });
  }
  function run() {
    var term = input.value.trim();
    state.term = term;
    asks.innerHTML = '';
    showAsks(term);
    if (!term) { grid.innerHTML = ''; return; }
    App.api.search(term).then(function (items) {
      if (state.term !== term || !document.body.contains(grid)) return;
      grid.innerHTML = items.length ? '' : '<p class="muted">' + T('Nic nie znaleziono') + '</p>';
      items.forEach(function (i) { add(grid, card(i)); });
      restoreFocus(state);
    }).catch(function (e) { failed(grid, e); });
  }
  input.submit = run;
  if (state.term) input.value = state.term;
  run();
};

// ---------- karta filmu i serialu ----------
Screens.detail = function (el, params, state) {
  var api = App.api;
  var main = add(el, h('<main class="scroll detail"></main>'));
  var data = api.item(params.id).then(function (item) {
    // Odcinek otwieramy na karcie jego serialu.
    var seriesId = item.Type === 'Series' ? item.Id : item.Type === 'Episode' ? item.SeriesId : null;
    if (!seriesId) return { item: item };
    return Promise.all([item.Type === 'Series' ? item : api.item(seriesId), api.seasons(seriesId), api.nextEpisode(seriesId)]).then(function (r) {
      return { item: r[0], seasons: r[1], next: item.Type === 'Episode' ? item : r[2] };
    });
  });
  load(main, data, function (d) {
    var item = d.item, series = !!d.seasons;
    var facts = [item.ProductionYear, series ? T('Sezony: {0}', d.seasons.length) : item.RunTimeTicks ? Lib.formatDuration(item.RunTimeTicks) : null]
      .concat((item.Genres || []).slice(0, 2)).filter(Boolean);
    var age = Lib.ageLabel(item.OfficialRating);
    var logo = api.logo(item);
    var head = add(main, h('<div class="hero" data-top><img class="bg" src="' + esc(api.backdrop(item) || '') + '" alt=""><div class="fade"></div><div class="info">' +
      '<b class="kind">' + (series ? T('SERIAL') : T('FILM')) + '</b>' +
      (logo ? '<img class="title-logo" src="' + esc(logo) + '" alt="">' : '<h1>' + esc(item.Name) + '</h1>') +
      '<p>' + esc(facts.join('  •  ')) + (age ? ' <span class="badge">' + esc(age) + '</span>' : '') +
      (item.CommunityRating ? ' <span class="badge">' + ICONS.star + ' ' + item.CommunityRating.toFixed(1) + '</span>' : '') + '</p>' +
      '<p class="overview">' + esc(item.Overview || '') + '</p><div class="actions"></div></div></div>'));
    var actions = head.querySelector('.actions');
    var target = series ? d.next : item;
    var position = target && target.UserData ? target.UserData.PlaybackPositionTicks : 0;
    if (!series || target) {
      var playIt = add(actions, btn('', function () { open('player', { id: target.Id }); }, 'primary', true));
      label(playIt, 'play', position ? T('Wznów od {0}', Lib.formatTime(position / Lib.TICKS)) : T('Oglądaj teraz')).setAttribute('data-key', 'play');
      if (position) label(add(actions, btn('', function () { open('player', { id: target.Id, fromStart: true }); })), 'restart', T('Od początku'));
    }
    var favorite = !!(item.UserData && item.UserData.IsFavorite);
    var favText = function () { fav.innerHTML = favorite ? ICONS.check + '<span>' + T('Na mojej liście') + '</span>' : '<span>' + T('+ Moja lista') + '</span>'; };
    var fav = add(actions, btn('', function () {
      favorite = !favorite;
      favText();
      api.setFavorite(item.Id, favorite).catch(function () { favorite = !favorite; favText(); });
    }));
    favText();
    fav.setAttribute('data-key', 'fav');

    if (series && d.seasons.length) {
      var picker = add(main, h('<div class="actions seasons"></div>'));
      var list = add(main, h('<div class="episodes"></div>'));
      var show = function (season) {
        state.season = season.Id;
        [].forEach.call(picker.children, function (b) { b.classList.toggle('primary', b.getAttribute('data-key') === 'season-' + season.Id); });
        list.innerHTML = '';
        api.episodes(item.Id, season.Id).then(function (episodes) {
          if (state.season !== season.Id || !document.body.contains(list)) return;
          list.innerHTML = '';
          episodes.forEach(function (e) {
            var seen = e.UserData && e.UserData.Played;
            var thumb = api.poster(e, 500);
            add(list, on(h('<button class="f episode' + (target && target.Id === e.Id ? ' current' : '') + '" data-key="' + e.Id + '">' +
              (thumb ? '<img src="' + esc(thumb) + '" alt="">' : '<i></i>') + '<div><h3>' + (e.IndexNumber || '') + '. ' + esc(e.Name) + (seen ? ' ' + ICONS.check : '') + '</h3>' +
              '<p class="muted">' + (e.RunTimeTicks ? Lib.formatDuration(e.RunTimeTicks) : '') + '</p><p>' + esc(e.Overview || '') + '</p></div></button>'), function () {
              open('player', { id: e.Id });
            }));
          });
          restoreFocus(state);
        }).catch(function (e) { failed(list, e); });
      };
      d.seasons.forEach(function (s) {
        add(picker, btn(s.Name, function () { show(s); })).setAttribute('data-key', 'season-' + s.Id);
      });
      var wanted = state.season || (target && target.SeasonId);
      show(d.seasons.filter(function (s) { return s.Id === wanted; })[0] || d.seasons[0]);
    }
    var people = (item.People || []).filter(function (p) { return p.Type === 'Actor'; }).slice(0, 8);
    if (people.length) add(main, h('<p class="cast muted">' + esc(T('Obsada: {0}', people.map(function (p) { return p.Name; }).join(', '))) + '</p>'));
    api.similar(item.Id).then(function (items) { if (document.body.contains(main)) row(main, T('Podobne'), items, false, 'similar-'); }).catch(function () {});
    restoreFocus(state);
  });
};

// ---------- ustawienia ----------
Screens.settings = function (el) {
  var main = shell(el, 'settings');
  main.innerHTML = '<header data-top><h1>' + T('Ustawienia') + '</h1></header><div class="settings"></div>';
  var box = main.querySelector('.settings');
  var p = App.profile;
  function item(title, hint, fn) {
    var b = add(box, on(h('<button class="f option"><h3></h3><p class="muted"></p></button>'), function () { fn(); }));
    b.firstChild.textContent = title;
    b.lastChild.textContent = hint;
    return b;
  }
  item(T('Konto i profile'), T('{0}  •  przełącz, dodaj lub usuń profil', p.userName), function () { reset('profiles'); }).setAttribute('data-first', '');

  var stored = profiles().some(function (x) { return x.userId === p.userId && x.server === p.server; });
  if (stored) {
    var setPin = function (pin) {
      p = App.profile = Object.assign({}, p, { pin: pin });
      saveProfile(p);
      render();
    };
    var ask = function (title, then) {
      pinDialog(title, function (pin, close) {
        if (p.pin !== Lib.pinHash(p.userId, pin)) return false;
        close();
        then();
      });
    };
    var fresh = function () {
      pinDialog(T('Nowy PIN (4 cyfry)'), function (first, close) {
        close();
        pinDialog(T('Powtórz nowy PIN'), function (second, closeAgain) {
          if (first !== second) return false;
          closeAgain();
          setPin(Lib.pinHash(p.userId, first));
        });
      });
    };
    item(p.pin ? T('Zmień PIN') : T('Ustaw PIN profilu'), p.pin ? T('Włączony') : T('Dla dziecka załóż w Jellyfin osobnego użytkownika tylko z bajkami, a swój profil zabezpiecz PIN-em'), function () {
      if (p.pin) ask(T('Obecny PIN'), fresh); else fresh();
    });
    if (p.pin) item(T('Usuń PIN'), '', function () { ask(T('Obecny PIN'), function () { setPin(null); }); });
  }
  var s = settings();
  function choice(title, key, options) {
    var index = function () { return Math.max(0, options.findIndex(function (o) { return o[0] === s[key]; })); };
    var b = item(title, options[index()][1], function () {
      s[key] = options[(index() + 1) % options.length][0];
      store.set('settings', s);
      b.lastChild.textContent = options[index()][1];
    });
  }
  var language = item(T('Język aplikacji'), { '': T('Jak w telewizorze'), pl: 'Polski', en: 'English', de: 'Deutsch' }[s.language] || T('Jak w telewizorze'), function () {
    var order = [''].concat(LANGUAGES);
    s.language = order[(order.indexOf(s.language) + 1) % order.length];
    store.set('settings', s);
    App.memory = {};
    render();
    Nav.focus(document.querySelector('#app [data-key="language"]'));
  });
  language.setAttribute('data-key', 'language');
  var spoken = [['pl', T('Polski')], ['en', T('Angielski')], ['de', T('Niemiecki')]];
  choice(T('Preferowany dźwięk'), 'audio', [['', T('Jak język aplikacji')]].concat(spoken, [['file', T('Jak w pliku')]]));
  choice(T('Preferowane napisy'), 'subtitles', [['', T('Wyłączone')]].concat(spoken));
  choice(T('Następny odcinek'), 'autoplay', [[true, T('Włączaj automatycznie')], [false, T('Nie włączaj')]]);
  choice(T('Transkodowanie'), 'transcode', [['auto', T('Tylko gdy trzeba')], ['off', T('Nigdy')]]);
  choice(T('Zwiastun na banerze'), 'trailers', [['sound', T('Z dźwiękiem, po 10 s')], ['muted', T('Bez dźwięku, po 10 s')], ['off', T('Wyłączony')]]);
  choice(T('Wygaszacz ekranu'), 'saver', [[true, T('Włączony, po 2 minutach')], [false, T('Wyłączony')]]);
  if (window.Boot) {
    var status = function () {
      return { checking: T('Sprawdzanie…'), current: T('Masz najnowszą wersję'), loading: T('Pobieranie…'), ready: T('Nowa wersja {0} pobrana. Naciśnij OK, aby ją uruchomić.', '0.1.' + Boot.ready),
        rejected: T('Wersja {0} nie uruchomiła się, działa poprzednia. Naciśnij OK, aby spróbować ponownie.', '0.1.' + Boot.latest),
        'package': T('Nowa wersja {0} wymaga ponownej instalacji z komputera', '0.1.' + Boot.latest), failed: T('Nie udało się sprawdzić. Naciśnij OK, aby spróbować ponownie.') }[Boot.status] || T('Naciśnij OK, aby sprawdzić');
    };
    var updates = item(T('Aktualizacje'), status(), function () { if (Boot.ready) location.reload(); else Boot.check(true); });
    updates.setAttribute('data-key', 'updates');
    Boot.changed = function () { updates.lastChild.textContent = status(); };
  }
  item(T('O aplikacji'), T('Kinora {0} dla telewizora', window.APP_VERSION || '') + ' ' + tvName() + '  •  GPL-3.0  •  github.com/gekomod/kinora', function () {});
};
