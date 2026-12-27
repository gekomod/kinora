// Czyste funkcje, testowane w Node (test/lib.test.js).
(function (root) {
  var TICKS = 10000000;
  var NEW_DAYS = 14;

  function isLocal(host) {
    return host.indexOf('.') < 0 || /\.(local|lan|home)$/.test(host) ||
      /^(10\.|127\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.|100\.(6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.)/.test(host);
  }

  // Adresy do sprawdzenia, gdy nie podano http:// ani https://.
  function serverCandidates(input) {
    var text = String(input || '').trim().replace(/\/+$/, '');
    if (!text || /\s/.test(text)) return [];
    if (text.indexOf('://') >= 0) return /^https?:\/\/[^\/]+/i.test(text) ? [text] : [];
    var authority = text.split('/')[0];
    var host = authority.replace(/:\d+$/, '').toLowerCase();
    if (!host) return [];
    var local = isLocal(host);
    var order = local ? ['http', 'https'] : ['https', 'http'];
    var list = [];
    if (!/:\d+$/.test(authority) && local && text.indexOf('/') < 0) list.push('http://' + text + ':8096', 'https://' + text + ':8920');
    order.forEach(function (s) { list.push(s + '://' + text); });
    return list;
  }

  function isNew(item, now) {
    var data = item.UserData || {};
    if (data.Played || data.PlaybackPositionTicks > 0) return false;
    var added = Date.parse(item.DateLastMediaAdded || item.DateCreated || '');
    return !isNaN(added) && (now - added) / 86400000 < NEW_DAYS;
  }

  function pad(n) { return (n < 10 ? '0' : '') + n; }

  function formatTime(seconds) {
    var s = Math.max(0, Math.floor(seconds));
    var m = Math.floor(s / 60) % 60;
    return s >= 3600 ? Math.floor(s / 3600) + ':' + pad(m) + ':' + pad(s % 60) : m + ':' + pad(s % 60);
  }

  function formatDuration(ticks) {
    var m = Math.floor(ticks / TICKS / 60);
    return m >= 60 ? Math.floor(m / 60) + ' h ' + (m % 60) + ' min' : m + ' min';
  }

  function ageLabel(rating) {
    var v = String(rating || '').trim();
    if (!v) return null;
    var n = v.replace(/^PL-/, '').replace(/\+$/, '');
    return /^\d+$/.test(n) ? n + '+' : v;
  }

  function parseTime(t) {
    return t.trim().split(':').reduce(function (sum, part) { return sum * 60 + parseFloat(part.replace(',', '.')); }, 0);
  }

  // Napisy VTT -> [{start, end, text}] w sekundach.
  function parseVtt(source) {
    var cues = [];
    String(source).replace(/\r/g, '').split(/\n\n+/).forEach(function (block) {
      var lines = block.split('\n');
      for (var i = 0; i < lines.length; i++) {
        var m = lines[i].match(/^\s*([\d:.,]+)\s+-->\s+([\d:.,]+)/);
        if (!m) continue;
        var text = lines.slice(i + 1).join('\n').replace(/<[^>]*>|\{\\[^}]*\}/g, '').trim();
        if (text) cues.push({ start: parseTime(m[1]), end: parseTime(m[2]), text: text });
        break;
      }
    });
    return cues;
  }

  // Znalezione napisy: najpierw pasujące do pliku, potem popularne.
  function sortSubtitles(list) {
    return list.map(function (s, i) { return { s: s, i: i }; }).sort(function (a, b) {
      return (b.s.IsHashMatch ? 1 : 0) - (a.s.IsHashMatch ? 1 : 0) || (b.s.DownloadCount || 0) - (a.s.DownloadCount || 0) || a.i - b.i;
    }).map(function (x) { return x.s; });
  }

  // Ścieżka, której wcześniej nie było. Numery ścieżek mogą się przesunąć, więc ich nie porównujemy.
  function newSubtitle(before, after) {
    function external(s) { return s.Type === 'Subtitle' && s.IsExternal; }
    function key(s) { return JSON.stringify([s.Path, s.DisplayTitle, s.Language, s.Codec]); }
    var known = before.filter(external).map(key);
    return after.filter(external).filter(function (s) {
      var i = known.indexOf(key(s));
      if (i >= 0) known.splice(i, 1);
      return i < 0;
    })[0] || null;
  }

  // Blokada przed dziećmi, nie szyfrowanie: tokeny i tak leżą w pamięci aplikacji.
  function pinHash(userId, pin) {
    var s = userId + ':' + pin, h = 2166136261;
    for (var i = 0; i < s.length; i++) h = Math.imul(h ^ s.charCodeAt(i), 16777619);
    return (h >>> 0).toString(16);
  }

  // Ścieżka dźwięku w danym języku albo -1. Pliki bez oznaczenia języka rozpoznajemy po nazwie ścieżki; audiodeskrypcja i komentarz tylko, gdy nie ma innej.
  var SPOKEN = { pl: [/^(pol|pl)\b/i, /(^|[^a-z])(pl|pol|polski|polish|lektor|dubbing)([^a-z]|$)/i], en: [/^(eng|en)\b/i, /(^|[^a-z])(eng|english|angielski)([^a-z]|$)/i], de: [/^(ger|deu|de)\b/i, /(^|[^a-z])(ger|german|deutsch|niemiecki)([^a-z]|$)/i] };
  function pickAudio(streams, language) {
    var rule = SPOKEN[language], best = -1, score = 0;
    if (!rule) return -1;
    streams.forEach(function (s, i) {
      var tag = s.Language && !/^(und|unk|mis|zxx)$/i.test(s.Language) ? s.Language : '', name = (s.Title || '') + ' ' + (s.DisplayTitle || '');
      var points = tag ? (rule[0].test(tag) ? 4 : 0) : rule[1].test(name) ? 2 : 0;
      if (points && /koment|comment|deskryp|descri/i.test(name)) points = 1;
      if (points > score) { score = points; best = i; }
    });
    return best;
  }

  // Dźwięk, którego telewizor nie odtworzy. LG nie zna też Opus i Vorbis poza plikami WebM, a w AVI także AAC i Dolby Digital Plus.
  function needsAudioTranscode(codec, lg, container) {
    if (/^(dts|dca|truehd|mlp)/i.test(codec || '')) return true;
    return !!lg && (/^(opus|vorbis)/i.test(codec || '') ? !/^webm/i.test(container || '') : /^avi/i.test(container || '') && /^(aac|eac3)/i.test(codec || ''));
  }

  // Serwer Kinory oznacza filmy DivX i Xvid z nierównym zapisem klatek. Samsung je otwiera, ale obraz się tnie, a telewizor nie zgłasza błędu.
  function needsVideoTranscode(video, lg) { return !lg && !!video && video.UnevenFrames === true; }

  var YT_ID = /^[A-Za-z0-9_-]{11}$/;
  function youtubeId(url) {
    var m = String(url || '').match(/^https?:\/\/(?:www\.|m\.)?(?:youtu\.be\/([^?&#\/]+)|youtube\.com\/watch\?(?:[^#]*&)?v=([^&#]+))/i);
    var id = m && (m[1] || m[2]);
    return id && YT_ID.test(id) ? id : null;
  }

  function words(text) {
    return String(text).toLowerCase().split(/[^0-9a-z\u00c0-\u024f\u0400-\u04ff]+/).filter(Boolean);
  }

  // Pierwszy wynik wyszukiwania, który ma w nazwie cały tytuł i słowo „zwiastun” lub „trailer”.
  function pickTrailer(page, titles) {
    var wanted = titles.filter(Boolean).map(words).filter(function (w) { return w.length; });
    var re = /"videoRenderer":\{"videoId":"([A-Za-z0-9_-]{11})"[\s\S]*?"title":\{"runs":\[\{"text":"((?:[^"\\]|\\.)*)"/g;
    var m;
    while ((m = re.exec(page))) {
      var found = words(m[2].replace(/\\u0026/g, ' '));
      var has = function (w) { return found.indexOf(w) >= 0; };
      if ((has('zwiastun') || has('trailer')) && wanted.some(function (t) { return t.every(has); })) return m[1];
    }
    return null;
  }

  var lib = {
    sortSubtitles: sortSubtitles, newSubtitle: newSubtitle, pickAudio: pickAudio, needsAudioTranscode: needsAudioTranscode, needsVideoTranscode: needsVideoTranscode, youtubeId: youtubeId, pickTrailer: pickTrailer,
    TICKS: TICKS, serverCandidates: serverCandidates, isNew: isNew, formatTime: formatTime,
    formatDuration: formatDuration, ageLabel: ageLabel, parseVtt: parseVtt, pinHash: pinHash
  };
  if (typeof module !== 'undefined') module.exports = lib;
  else root.Lib = lib;
})(this);
