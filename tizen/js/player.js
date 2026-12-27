// Odtwarzacz: AVPlay na Samsungu, <video> na LG (i w testach w przeglądarce).
// Starsze Chromium nie zwraca z play() obietnicy.
function quietPlay(video) { var p = video.play(); if (p) p.catch(function () {}); }
function createEngine(url, events) {
  var av = window.webapis && window.webapis.avplay;
  if (!av) {
    var layer = document.getElementById('av'); // tylko w wersji dla Samsunga
    if (layer) layer.style.display = 'none';
    var v = WEB ? WEB.video() : document.createElement('video'), heard = [];
    var listen = function (name, fn) { v.addEventListener(name, fn); heard.push([name, fn]); };
    v.className = 'video';
    document.body.insertBefore(v, document.body.firstChild);
    return {
      start: function (at) {
        listen('loadedmetadata', function () {
          if (at > 0 && Math.abs(v.currentTime - at) > 1) v.currentTime = at;
          events.ready();
          if (WEB) WEB.play(v, events.blocked); else quietPlay(v);
        });
        listen('timeupdate', function () { events.time(v.currentTime); });
        listen('ended', events.ended);
        listen('waiting', function () { events.buffering(true); });
        listen('playing', function () { events.buffering(false); });
        listen('error', events.error);
        if (WEB) WEB.attach(v, url, at, events.error); else v.src = url;
      },
      duration: function () { return v.duration || 0; },
      play: function () { quietPlay(v); },
      pause: function () { v.pause(); },
      seek: function (t, done) { v.currentTime = t; done(); },
      // Przełączanie ścieżek w <video> zależy od modelu telewizora.
      canSelectAudio: function () { return !!v.audioTracks && v.audioTracks.length > 1; },
      audioTracks: function () { return Array.prototype.map.call(v.audioTracks || [], function (x, i) { return i; }); },
      setAudio: function (index) { for (var i = 0; v.audioTracks && i < v.audioTracks.length; i++) v.audioTracks[i].enabled = i === index; },
      suspend: function () { v.pause(); },
      restore: function () {},
      close: function () {
        heard.forEach(function (x) { v.removeEventListener(x[0], x[1]); });
        if (WEB) WEB.detach();
        v.removeAttribute('src'); v.load(); v.remove();
      }
    };
  }
  return {
    start: function (at) {
      try {
        av.open(url);
        av.setListener({
          oncurrentplaytime: function (ms) { events.time(ms / 1000); },
          onbufferingstart: function () { events.buffering(true); },
          onbufferingcomplete: function () { events.buffering(false); },
          onstreamcompleted: events.ended,
          onerror: events.error
        });
        av.setDisplayRect(0, 0, 1920, 1080);
        av.setDisplayMethod('PLAYER_DISPLAY_MODE_LETTER_BOX');
        av.prepareAsync(function () {
          var go = function () { try { av.play(); events.ready(); } catch (e) { events.error(); } };
          if (at > 0) av.seekTo(Math.floor(at * 1000), go, go); else go();
        }, events.error);
      } catch (e) { events.error(); }
    },
    duration: function () { try { return av.getDuration() / 1000; } catch (e) { return 0; } },
    play: function () { try { av.play(); } catch (e) { /* jeszcze się ładuje */ } },
    pause: function () { try { av.pause(); } catch (e) { /* jeszcze się ładuje */ } },
    seek: function (t, done) { try { av.seekTo(Math.floor(t * 1000), done, done); } catch (e) { done(); } },
    canSelectAudio: function () { return true; },
    audioTracks: function () {
      try { return av.getTotalTrackInfo().filter(function (x) { return x.type === 'AUDIO'; }).map(function (x) { return x.index; }); } catch (e) { return []; }
    },
    setAudio: function (index) { try { av.setSelectTrack('AUDIO', index); } catch (e) { /* TV nie obsługuje tej ścieżki */ } },
    suspend: function () { try { av.suspend(); } catch (e) { /* nic nie gra */ } },
    restore: function () { try { av.restore(); av.pause(); } catch (e) { /* nic nie gra */ } },
    close: function () { try { av.stop(); av.close(); } catch (e) { /* już zamknięty */ } }
  };
}

var LANGS = { pl: ['pol', 'pl'], en: ['eng', 'en'], de: ['ger', 'deu', 'de'] };
var TEXT_SUBS = ['subrip', 'srt', 'ass', 'ssa', 'vtt', 'webvtt', 'mov_text', 'text'];
var Player = null;

Screens.player = function (el, params) {
  var api = App.api;
  el.className = 'screen player';
  el.innerHTML = '<div class="subs"></div><div class="spinner"></div><div class="osd-top hidden"></div><div class="osd hidden"><h2></h2><div class="bar f"><span class="now"></span><div class="track"><s></s><b class="tip hidden"></b></div><span class="total"></span></div><div class="actions"></div></div>';
  var osd = el.querySelector('.osd'), top = el.querySelector('.osd-top'), subs = el.querySelector('.subs'), spinner = el.querySelector('.spinner');
  var engine = null, item = null, sourceId = null, container = null, position = 0, paused = false, ready = false, closed = false;
  var cues = [], audio = 0, subtitle = -1, audioStreams = [], subStreams = [], hideTimer = null, reportTimer = null;
  var pending = null, seekTimer = null, dragging = false, steps = 0, stepAt = 0, stepDir = 0;
  // 0: oryginalny plik, 1: serwer przerabia dźwięk, 2: serwer przerabia całość.
  var level = 0, jerky = false, picture = null, session = null, run = 0, menu = null;

  function report(kind) {
    if (ready) api.report(kind, item.Id, sourceId, position, paused, session).catch(function () {});
  }
  function draw() {
    var duration = engine ? engine.duration() : 0;
    var shown = pending !== null ? pending : position;
    osd.querySelector('.now').textContent = Lib.formatTime(shown);
    osd.querySelector('.total').textContent = Lib.formatTime(duration);
    osd.querySelector('s').style.width = (duration ? Math.min(100, shown * 100 / duration) : 0) + '%';
  }
  function showOsd() {
    osd.classList.remove('hidden');
    el.classList.add('controls');
    top.classList.remove('hidden');
    draw();
    clearTimeout(hideTimer);
    if (!paused && !dragging) hideTimer = setTimeout(hideOsd, 5000);
  }
  function hideOsd() {
    osd.classList.add('hidden');
    el.classList.remove('controls');
    top.classList.add('hidden');
    Nav.focus(null);
  }
  // Logo filmu lub serialu w lewym górnym rogu; bez logo na serwerze zostaje tytuł.
  function showLogo(it) {
    var id = it.ImageTags && it.ImageTags.Logo ? it.Id : it.ParentLogoItemId;
    var title = h('<h1></h1>');
    title.textContent = it.SeriesName || it.Name;
    if (!id) { top.appendChild(title); return; }
    var img = h('<img alt="">');
    img.onerror = function () { if (top.contains(img)) top.replaceChild(title, img); };
    img.src = api.image(id, 'Logo', 600);
    top.appendChild(img);
  }
  function setPaused(value) {
    if (!ready) return;
    paused = value;
    if (paused) engine.pause(); else engine.play();
    label(playButton, paused ? 'play' : 'pause', paused ? T('Odtwarzaj') : T('Pauza'));
    report('progress');
    showOsd();
  }
  // Czas nad paskiem w miejscu, do którego przewijamy.
  function showTip(at) {
    var tip = osd.querySelector('.tip'), duration = engine ? engine.duration() : 0;
    tip.classList.toggle('hidden', at === null);
    if (at === null) return;
    tip.textContent = Lib.formatTime(at);
    tip.style.left = (duration ? Math.min(100, at * 100 / duration) : 0) + '%';
  }
  // Pilot na pasku: krok 10 s, a przy szybkim naciskaniu lub przytrzymaniu coraz większy.
  function scrub(dir) {
    if (!ready) return;
    var now = Date.now();
    steps = dir === stepDir && now - stepAt < 400 ? steps + 1 : 1;
    stepAt = now;
    stepDir = dir;
    seekBy(dir * (steps <= 8 ? 10 : steps <= 20 ? 30 : Math.max(60, Math.round((engine.duration() || 0) / 60))), 800);
    showTip(pending);
  }
  // Kolejne naciśnięcia zbieramy w jedno przewinięcie.
  function seekBy(delta, wait) {
    if (!ready) return;
    var duration = engine.duration() || Infinity;
    pending = Math.max(0, Math.min(duration - 1, (pending !== null ? pending : position) + delta));
    showOsd();
    clearTimeout(seekTimer);
    seekTimer = setTimeout(commitSeek, wait || 400);
  }
  function commitSeek() {
    var target = pending;
    clearTimeout(seekTimer);
    showTip(null);
    if (target === null || !ready) return;
    engine.seek(target, function () { position = target; if (pending === target) pending = null; draw(); report('progress'); });
  }
  // Czas pod kursorem na pasku.
  function timeAt(clientX) {
    var r = osd.querySelector('.track').getBoundingClientRect();
    var duration = engine.duration() || 0;
    return Math.max(0, Math.min(duration - 1, (clientX - r.left) / r.width * duration));
  }
  function pointer(type, e) {
    if (el.querySelector('.center')) return;
    var onBar = !!e.target.closest('.bar');
    if (type === 'down' && onBar && ready) {
      dragging = true;
      clearTimeout(seekTimer);
      pending = timeAt(e.clientX);
      showOsd();
    } else if (type === 'move') {
      if (dragging) pending = timeAt(e.clientX);
      showOsd();
      showTip(ready && (onBar || dragging) ? timeAt(e.clientX) : null);
    } else if (type === 'up' && dragging) {
      dragging = false;
      pending = timeAt(e.clientX);
      commitSeek();
      showOsd();
    } else if (type === 'click' && !e.target.closest('.osd, .osd-top, .web-back')) {
      // Palcem: dotknięcie pokazuje i chowa sterowanie.
      if (WEB && WEB.touched()) { if (osd.classList.contains('hidden')) showOsd(); else hideOsd(); }
      else setPaused(!paused);
    }
  }
  function trackName(list, i, off) {
    return i < 0 || !list[i] ? off : (list[i].DisplayTitle || list[i].Language || String(i + 1));
  }
  function pickSubtitle(i) {
    subtitle = i;
    cues = [];
    subs.textContent = '';
    subButton.textContent = T('Napisy: {0}', trackName(subStreams, i, T('wyłączone')));
    if (i < 0) return;
    fetch(api.subtitleUrl(item.Id, sourceId, subStreams[i].Index)).then(function (r) { return r.ok ? r.text() : ''; }).then(function (text) {
      if (subtitle === i) cues = Lib.parseVtt(text);
    }).catch(function () {});
  }
  function textSubtitles(streams) {
    return streams.filter(function (s) { return s.Type === 'Subtitle' && TEXT_SUBS.indexOf(String(s.Codec).toLowerCase()) >= 0; });
  }
  function openMenu() {
    if (!item || !sourceId || menu) return;
    menu = openSubtitles({
      itemId: item.Id, sourceId: sourceId, streams: subStreams, selected: subtitle,
      pick: pickSubtitle,
      added: function (all, added) {
        if (closed) return;
        subStreams = textSubtitles(all);
        pickSubtitle(subStreams.indexOf(added));
      },
      closed: function () { menu = null; if (!closed) showOsd(); }
    });
  }
  function supported(i) {
    if (WEB) return !audioStreams[i] || WEB.hears(audioStreams[i].Codec);
    return !audioStreams[i] || !Lib.needsAudioTranscode(audioStreams[i].Codec, !!window.PalmSystem, container);
  }
  // Poziom, na którym serwer zmienia sam dźwięk. Przeglądarka dostaje tak tylko H.264, resztę serwer przerabia w całości.
  function audioLevel() { return WEB && !WEB.copies(picture) ? 2 : 1; }
  function canTranscode() { return settings().transcode !== 'off'; }
  // Od czego zacząć: 0 oryginał, 1 dźwięk z serwera, 2 obraz i dźwięk z serwera.
  function firstLevel() { return !canTranscode() ? 0 : jerky ? 2 : supported(audio) && !(WEB && !WEB.sees(picture, container)) ? 0 : audioLevel(); }
  // Serwer nie przygotował filmu, który tylko by się zacinał: lepszy taki obraz niż żaden.
  function original() {
    if (!jerky || level !== 2) return false;
    jerky = false;
    start(firstLevel());
    return true;
  }
  function chooseAudio(i) {
    audio = i;
    var needed = level === 2 ? 2 : canTranscode() && (!supported(i) || (i > 0 && !engine.canSelectAudio()) || (WEB && !WEB.sees(picture, container))) ? audioLevel() : 0;
    // Zmiana ścieżki w strumieniu z serwera wymaga nowego strumienia.
    if (needed || level || !engine) { report('stop'); start(needed); } else pickAudio(i);
  }
  function pickAudio(i) {
    audio = i;
    var tracks = engine.audioTracks();
    if (tracks[i] !== undefined) engine.setAudio(tracks[i]);
    audioButton.textContent = T('Dźwięk: {0}', trackName(audioStreams, i, '—'));
  }
  function preferred(streams, language) {
    var codes = LANGS[language] || [];
    return streams.findIndex(function (s) { return codes.indexOf(String(s.Language).toLowerCase()) >= 0; });
  }
  function fail() {
    if (closed || el.querySelector('.center')) return;
    if (menu) menu.close();
    spinner.remove();
    var why = canTranscode() ? T('Serwer też nie przygotował pliku. Sprawdź w Jellyfin, czy ten użytkownik może transkodować.') : T('Transkodowanie jest wyłączone w Ustawieniach.');
    var box = add(el, h('<div class="center"><p>' + (WEB ? T('Przeglądarka nie potrafi odtworzyć tego pliku.') : T('Telewizor nie potrafi odtworzyć tego pliku.')) + '<br>' + why + '</p></div>'));
    add(box, btn(T('Wstecz'), back, 'primary', true));
    Nav.first();
  }
  function finished() {
    var next = settings().autoplay && item.Type === 'Episode' && item.SeriesId && item.SeasonId ?
      api.episodes(item.SeriesId, item.SeasonId).then(function (list) {
        var i = list.findIndex(function (e) { return e.Id === item.Id; });
        return i >= 0 ? list[i + 1] : null;
      }).catch(function () { return null; }) : Promise.resolve(null);
    next.then(function (n) {
      if (closed) return;
      if (n) { close(); App.stack[App.stack.length - 1] = { name: 'player', params: { id: n.Id, fromStart: true } }; render(); }
      else back();
    });
  }
  function stopServer() {
    if (session) api.stopTranscode(session).catch(function () {});
    session = null;
  }
  function close() {
    if (closed) return;
    report('stop');
    stopServer();
    closed = true;
    if (menu) menu.close();
    clearTimeout(hideTimer); clearTimeout(seekTimer); clearInterval(reportTimer);
    if (engine) engine.close();
    document.body.classList.remove('playing');
    App.memory.home = null;
    Player = null;
  }

  var actions = el.querySelector('.actions');
  var playButton = add(actions, btn('', function () { setPaused(!paused); }, 'primary', true));
  label(playButton, 'pause', T('Pauza'));
  add(actions, btn('−10 s', function () { seekBy(-10); }));
  add(actions, btn('+30 s', function () { seekBy(30); }));
  var audioButton = add(actions, btn(T('Dźwięk'), function () { if (audioStreams.length) chooseAudio((audio + 1) % audioStreams.length); showOsd(); }));
  var subButton = add(actions, btn(T('Napisy: {0}', T('wyłączone')), openMenu));

  if (WEB && WEB.canFull()) add(actions, btn(T('Pełny ekran'), WEB.full));

  var bar = osd.querySelector('.bar');
  // Klawisze, gdy zaznaczony jest pasek; true, gdy klawisz został obsłużony.
  function barKey(code) {
    if (code === KEYS.LEFT) scrub(-1);
    else if (code === KEYS.RIGHT) scrub(1);
    else if (code === KEYS.OK) { if (pending !== null) { commitSeek(); showOsd(); } else setPaused(!paused); }
    else if (code === KEYS.DOWN) { showOsd(); Nav.focus(playButton); }
    else if ((code === KEYS.BACK || code === KEYS.ESC) && pending !== null) { clearTimeout(seekTimer); pending = null; showTip(null); showOsd(); }
    else return false;
    return true;
  }

  Player = {
    close: close,
    pointer: pointer,
    // Buforowanie też liczy się jako odtwarzanie; ekran z błędem już nie.
    playing: function () { return !paused && !el.querySelector('.center'); },
    wheel: function (dir) { if (!el.querySelector('.center')) seekBy(dir * 10); },
    suspend: function () { if (engine && ready) { report('progress'); engine.suspend(); } },
    restore: function () { if (engine && ready) { engine.restore(); paused = true; label(playButton, 'play', T('Odtwarzaj')); showOsd(); } },
    // Zwraca true, gdy klawisz został obsłużony.
    key: function (code) {
      if (el.querySelector('.center')) return false;
      var hiddenNow = osd.classList.contains('hidden');
      if (code === KEYS.PLAY_PAUSE) setPaused(!paused);
      else if (code === KEYS.PLAY) setPaused(false);
      else if (code === KEYS.PAUSE) setPaused(true);
      else if (code === KEYS.STOP) back();
      else if (code === KEYS.FF) seekBy(30);
      else if (code === KEYS.RW) seekBy(-10);
      else if (!hiddenNow && Nav.current === bar && barKey(code)) return true;
      else if (code === KEYS.BACK || code === KEYS.ESC) { if (hiddenNow || paused) return false; hideOsd(); }
      else if (hiddenNow && (code === KEYS.LEFT || code === KEYS.RIGHT)) { showOsd(); Nav.focus(bar); scrub(code === KEYS.LEFT ? -1 : 1); }
      else if (hiddenNow && code === KEYS.UP) { showOsd(); Nav.focus(bar); }
      else if (hiddenNow && code === KEYS.OK) { setPaused(!paused); Nav.focus(playButton); }
      else if (hiddenNow) { showOsd(); Nav.focus(playButton); }
      else { showOsd(); return false; }
      return true;
    }
  };

  function heading() {
    var name = item.Type === 'Episode' ? item.SeriesName + ' · S' + item.ParentIndexNumber + ':' + T('O') + item.IndexNumber + ' ' + item.Name : item.Name;
    osd.querySelector('h2').textContent = name + (level ? ' · ' + T('Transkodowanie') : '');
  }
  // Uruchamia (lub uruchamia od nowa) odtwarzanie od bieżącego miejsca.
  function start(wanted) {
    var mine = ++run;
    level = wanted;
    ready = false;
    pending = null;
    showTip(null);
    dragging = false;
    clearTimeout(seekTimer);
    clearInterval(reportTimer);
    if (engine) engine.close();
    engine = null;
    stopServer();
    spinner.style.display = '';
    heading();
    var stream = level ? api.transcode(item.Id, sourceId, audioStreams[audio] ? audioStreams[audio].Index : undefined, level === 1) :
      Promise.resolve({ url: api.streamUrl(item.Id, sourceId), session: null });
    stream.then(function (to) {
      if (closed || mine !== run) return;
      session = to.session;
      engine = createEngine(to.url, {
        ready: function () {
          if (closed || mine !== run || ready) return;
          // Wybrana ścieżka, której <video> nie potrafi włączyć: poda ją serwer.
          if (!level && audio > 0 && !engine.canSelectAudio()) {
            if (canTranscode()) { start(audioLevel()); return; }
            audio = 0;
          }
          ready = true;
          spinner.style.display = 'none';
          // W strumieniu z serwera jest już tylko wybrana ścieżka.
          if (!level && audio > 0) pickAudio(audio); else audioButton.textContent = T('Dźwięk: {0}', trackName(audioStreams, audio, '—'));
          paused = false;
          label(playButton, 'pause', T('Pauza'));
          report('start');
          reportTimer = setInterval(function () { report('progress'); }, 10000);
          showOsd();
          Nav.focus(playButton);
        },
        time: function (t) {
          if (mine !== run) return;
          position = t;
          var cue = cues.filter(function (c) { return t >= c.start && t <= c.end; });
          var text = cue.map(function (c) { return c.text; }).join('\n');
          if (subs.textContent !== text) subs.textContent = text;
          if (!osd.classList.contains('hidden')) draw();
        },
        // Przeglądarka nie pozwoliła włączyć filmu bez dotknięcia: czekamy na „Odtwarzaj”.
        blocked: function () {
          if (closed || mine !== run) return;
          paused = true;
          label(playButton, 'play', T('Odtwarzaj'));
          showOsd();
        },
        buffering: function (on) { if (mine === run) spinner.style.display = on ? '' : 'none'; },
        ended: function () { if (mine === run) finished(); },
        error: function () { if (mine === run) broken(); }
      });
      engine.start(position);
    }).catch(function () { if (mine === run && !original()) fail(); });
  }
  function broken() {
    if (closed || original()) return;
    // Telewizor nie dał rady: prosimy serwer o całość w H.264.
    if (level < 2 && canTranscode()) start(2); else { run++; fail(); }
  }

  api.item(params.id).then(function (it) {
    if (closed) return;
    item = it;
    var source = (it.MediaSources || [])[0];
    if (!source) { fail(); return; }
    sourceId = source.Id;
    container = source.Container;
    var streams = source.MediaStreams || [];
    audioStreams = streams.filter(function (s) { return s.Type === 'Audio'; });
    subStreams = textSubtitles(streams);
    showLogo(it);
    position = params.fromStart || !it.UserData ? 0 : (it.UserData.PlaybackPositionTicks || 0) / Lib.TICKS;
    document.body.classList.add('playing');
    var s = settings();
    audio = Math.max(0, preferred(audioStreams, s.audio));
    // Gdy wybrana ścieżka nie zagra, a w tym samym języku jest inna, bierzemy tę inną.
    if (!supported(audio)) {
      var other = audioStreams.findIndex(function (x, i) { return supported(i) && x.Language === audioStreams[audio].Language; });
      if (other >= 0) audio = other;
    }
    pickSubtitle(preferred(subStreams, s.subtitles));
    var video = streams.filter(function (s) { return s.Type === 'Video'; })[0];
    picture = video;
    jerky = Lib.needsVideoTranscode(video, !!window.PalmSystem);
    start(firstLevel());
  }).catch(function (e) { failed(el, e); });
};
