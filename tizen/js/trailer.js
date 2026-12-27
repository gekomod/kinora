// Zwiastun na banerze: włącza się, gdy fokus zostaje na jednej pozycji przez 10 s.
// YouTube nie działa w stronie otwartej z pliku (błąd 153), więc jego odtwarzacz siedzi na stronie https.
var TRAILER_PAGE = 'https://gekomod.github.io/kinora/trailer.html';

var youtubeCache = {};
function searchYoutube(item) {
  if (youtubeCache[item.Id] !== undefined) return Promise.resolve(youtubeCache[item.Id]);
  var code = lang(), region = { pl: 'PL', en: 'US', de: 'DE' }[code];
  var query = item.Name + ' ' + (item.ProductionYear || '') + (code === 'pl' ? ' zwiastun' : ' trailer');
  var titles = [item.Name, item.OriginalTitle];
  var text = function (r) { return r.ok ? r.text() : ''; };
  // Najpierw API strony (bez ekranu zgody na ciasteczka), potem zwykłe wyniki. Żadne nie jest oficjalne.
  return fetch('https://www.youtube.com/youtubei/v1/search?prettyPrint=false', {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ context: { client: { clientName: 'WEB', clientVersion: '2.20250101.00.00', hl: code, gl: region } }, query: query })
  }).then(text).catch(function () { return ''; }).then(function (page) {
    var id = Lib.pickTrailer(page, titles);
    if (id) return id;
    return fetch('https://www.youtube.com/results?search_query=' + encodeURIComponent(query)).then(text)
      .then(function (html) { return Lib.pickTrailer(html, titles); });
  }).then(function (id) { youtubeCache[item.Id] = id; return id; }, function () { return null; });
}

// Kolejność: plik zwiastuna na serwerze, link z metadanych, wyszukiwanie (tylko Samsung).
function findTrailer(api, item) {
  return api.items0('Items/' + item.Id + '/LocalTrailers').catch(function () { return []; }).then(function (local) {
    if (local && local.length) {
      var source = local[0].MediaSources && local[0].MediaSources[0];
      return { file: api.streamUrl(local[0].Id, source ? source.Id : local[0].Id) };
    }
    var linked = (item.RemoteTrailers || []).map(function (t) { return Lib.youtubeId(t.Url); }).filter(Boolean)[0];
    if (linked) return { youtube: linked };
    if (window.PalmSystem || WEB) return null; // LG i przeglądarka: bez wyszukiwania, bo YouTube nie ma do niego oficjalnego API
    return searchYoutube(item).then(function (id) { return id ? { youtube: id } : null; });
  });
}

var HeroTrailer = {
  item: null, box: null, node: null, timer: null, watchdog: null,
  // Wywoływane przy każdej zmianie fokusu.
  update: function (focused) {
    var box = focused && focused.closest('.hero');
    var item = box && box.trailerItem;
    if (!item || settings().trailers === 'off') { HeroTrailer.stop(); return; }
    if (HeroTrailer.item === item && HeroTrailer.box === box) return;
    HeroTrailer.stop();
    HeroTrailer.item = item;
    HeroTrailer.box = box;
    HeroTrailer.timer = setTimeout(function () {
      findTrailer(App.api, item).then(function (trailer) {
        if (trailer && HeroTrailer.item === item && document.body.contains(box)) HeroTrailer.play(box, trailer);
      });
    }, window.TRAILER_DELAY || 10000);
  },
  play: function (box, trailer) {
    var muted = settings().trailers === 'muted';
    var node;
    if (trailer.file) {
      node = document.createElement('video');
      node.muted = muted;
      node.addEventListener('playing', function () { node.classList.add('on'); clearTimeout(HeroTrailer.watchdog); });
      node.addEventListener('ended', HeroTrailer.remove);
      node.addEventListener('error', HeroTrailer.remove);
      node.src = trailer.file;
    } else {
      node = document.createElement('iframe');
      node.setAttribute('allow', 'autoplay; encrypted-media');
      node.setAttribute('tabindex', '-1');
      node.src = (window.TRAILER_PAGE_TEST || TRAILER_PAGE) + '#v=' + trailer.youtube + (muted ? '&muted=1' : '') + '&l=' + lang();
    }
    node.className = 'trailer';
    box.insertBefore(node, box.querySelector('.fade'));
    HeroTrailer.node = node;
    if (trailer.file) quietPlay(node);
    // Nic nie gra po 15 s: zostaje sam obrazek.
    HeroTrailer.watchdog = setTimeout(HeroTrailer.remove, 15000);
  },
  remove: function () {
    clearTimeout(HeroTrailer.watchdog);
    var node = HeroTrailer.node;
    HeroTrailer.node = null;
    if (!node) return;
    if (node.tagName === 'VIDEO') { node.pause(); node.removeAttribute('src'); node.load(); }
    node.remove();
  },
  stop: function () {
    clearTimeout(HeroTrailer.timer);
    HeroTrailer.remove();
    HeroTrailer.item = HeroTrailer.box = null;
  }
};

window.addEventListener('message', function (e) {
  var node = HeroTrailer.node;
  if (!node || node.tagName !== 'IFRAME' || e.source !== node.contentWindow) return;
  if (e.data === 'kinora:playing') { node.classList.add('on'); clearTimeout(HeroTrailer.watchdog); }
  if (e.data === 'kinora:ended' || e.data === 'kinora:error') HeroTrailer.remove();
});
