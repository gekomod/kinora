// Menu napisów w odtwarzaczu: wybór ścieżki i szukanie nowych przez serwer.
// options: { itemId, sourceId, streams, selected, pick(i), added(stream), closed() }
function openSubtitles(options) {
  var modal = document.getElementById('modal');
  var before = Nav.current;
  // run: odpowiedź na poprzednie pytanie nie może nadpisać nowszego ekranu.
  var run = 0, open = true, downloading = false;
  var spoken = [['pl', T('Polski')], ['en', T('Angielski')], ['de', T('Niemiecki')]];
  var preferred = settings().subtitles || lang();

  function close() {
    if (!open) return;
    open = false;
    modal.innerHTML = '';
    Modal.close = null;
    if (before && document.body.contains(before)) Nav.focus(before); else Nav.first();
    options.closed();
  }
  function dialog(title) {
    modal.innerHTML = '<div class="shade"><div class="dialog wide"><h2>' + esc(title) + '</h2><div class="actions"></div><div class="scroll list"></div></div></div>';
    return modal.querySelector('.list');
  }
  function option(list, title, details, fn, first) {
    return add(list, on(h('<button class="f option"' + (first ? ' data-first' : '') + '><b>' + esc(title) + '</b>' + (details ? '<p class="muted">' + esc(details) + '</p>' : '') + '</button>'), fn));
  }

  function tracks() {
    run++;
    var list = dialog(T('Napisy'));
    [-1].concat(options.streams.map(function (_, i) { return i; })).forEach(function (i) {
      var s = options.streams[i], on = i === options.selected;
      var row = option(list, s ? s.DisplayTitle || s.Language || String(i + 1) : T('Wyłączone'), '', function () { close(); options.pick(i); }, on);
      if (on) row.insertAdjacentHTML('afterbegin', ICONS.check);
    });
    option(list, T('Szukaj napisów…'), '', function () { search(preferred); }).insertAdjacentHTML('afterbegin', ICONS.search);
    Modal.close = close;
    Nav.first();
  }

  function message(list, text) { list.innerHTML = '<p class="note">' + esc(text) + '</p>'; }
  function failure(e) {
    return e && e.status === 403 ? T('Ten użytkownik nie może pobierać napisów. Administrator włączy to w Jellyfin, w ustawieniach użytkownika.') : T('Nie można połączyć z serwerem');
  }

  function search(language) {
    var mine = ++run;
    var list = dialog(T('Szukaj napisów…'));
    spoken.forEach(function (l) {
      add(modal.querySelector('.actions'), btn(l[1], function () { if (!downloading) search(l[0]); }, l[0] === language ? 'primary' : '', l[0] === language));
    });
    message(list, T('Szukanie…'));
    Modal.close = tracks;
    Nav.first();
    App.api.findSubtitles(options.itemId, language).then(function (found) {
      if (!open || mine !== run) return;
      if (!found.length) { message(list, T('Nie znaleziono napisów. Jeśli tak jest zawsze, sprawdź w Jellyfin wtyczkę z napisami, np. OpenSubtitles.')); return; }
      list.innerHTML = '';
      found.forEach(function (s) {
        var details = [s.IsHashMatch ? T('pasują do pliku') : '', typeof s.DownloadCount === 'number' ? T('Pobrania: {0}', String(s.DownloadCount)) : ''].filter(Boolean).join('  •  ');
        option(list, s.Name, details, function () { download(s, list, mine); });
      });
    }).catch(function (e) { if (open && mine === run) message(list, failure(e)); });
  }

  // Zamknięcie okna nie przerywa pobierania: napisy włączą się, gdy będą gotowe.
  function download(subtitle, list, mine) {
    if (downloading) return;
    downloading = true;
    message(list, T('Pobieranie napisów…'));
    Nav.first();
    App.api.addSubtitle(options.itemId, options.sourceId, subtitle.Id).then(function (streams) {
      downloading = false;
      // Lista ścieżek jest już nieaktualna, więc menu zamykamy zawsze.
      if (streams) { close(); options.added(streams.all, streams.added); }
      else if (open && mine === run) message(list, T('Napisy się nie pojawiły. Serwer mógł ich nie pobrać, np. z powodu limitu OpenSubtitles.'));
    }).catch(function (e) { downloading = false; if (open && mine === run) message(list, failure(e)); });
  }

  tracks();
  return { close: close };
}
