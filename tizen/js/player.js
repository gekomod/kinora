// Odtwarzacz: AVPlay na telewizorze, <video> w przeglądarce (testy).
function createEngine(url, events) {
  var av = window.webapis && window.webapis.avplay;
  if (!av) {
    document.getElementById('av').style.display = 'none';
    var v = document.createElement('video');
    v.className = 'video';
    document.body.insertBefore(v, document.body.firstChild);
    return {
      start: function (at) {
        v.src = url;
        v.addEventListener('loadedmetadata', function () { v.currentTime = at; v.play().catch(function () {}); events.ready(); });
        v.addEventListener('timeupdate', function () { events.time(v.currentTime); });
        v.addEventListener('ended', events.ended);
        v.addEventListener('error', events.error);
      },
      duration: function () { return v.duration || 0; },
      play: function () { v.play().catch(function () {}); },
      pause: function () { v.pause(); },
      seek: function (t, done) { v.currentTime = t; done(); },
      audioTracks: function () { return []; },
      setAudio: function () {},
      suspend: function () { v.pause(); },
      restore: function () {},
      close: function () { v.removeAttribute('src'); v.load(); v.remove(); }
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
  el.innerHTML = '<div class="subs"></div><div class="spinner"></div><div class="osd-top hidden"></div><div class="osd hidden"><h2></h2><div class="bar"><span class="now"></span><div class="track"><s></s></div><span class="total"></span></div><div class="actions"></div></div>';
  var osd = el.querySelector('.osd'), top = el.querySelector('.osd-top'), subs = el.querySelector('.subs'), spinner = el.querySelector('.spinner');
  var engine = null, item = null, sourceId = null, position = 0, paused = false, ready = false, closed = false;
  var cues = [], audio = 0, subtitle = -1, audioStreams = [], subStreams = [], hideTimer = null, reportTimer = null;
  var pending = null, seekTimer = null;

  function report(kind) {
    if (ready) api.report(kind, item.Id, sourceId, position, paused).catch(function () {});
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
    top.classList.remove('hidden');
    draw();
    clearTimeout(hideTimer);
    if (!paused) hideTimer = setTimeout(hideOsd, 5000);
  }
  function hideOsd() {
    osd.classList.add('hidden');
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
  // Kolejne naciśnięcia zbieramy w jedno przewinięcie.
  function seekBy(delta) {
    if (!ready) return;
    var duration = engine.duration() || Infinity;
    pending = Math.max(0, Math.min(duration - 1, (pending !== null ? pending : position) + delta));
    showOsd();
    clearTimeout(seekTimer);
    seekTimer = setTimeout(function () {
      var target = pending;
      engine.seek(target, function () { position = target; pending = null; draw(); report('progress'); });
    }, 400);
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
    spinner.remove();
    var box = add(el, h('<div class="center"><p>' + T('Telewizor nie potrafi odtworzyć tego pliku.') + '<br>' + T('Kinora nie zleca serwerowi transkodowania.') + '</p></div>'));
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
  function close() {
    if (closed) return;
    report('stop');
    closed = true;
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
  var audioButton = add(actions, btn(T('Dźwięk'), function () { if (audioStreams.length) pickAudio((audio + 1) % audioStreams.length); showOsd(); }));
  var subButton = add(actions, btn(T('Napisy: {0}', T('wyłączone')), function () { pickSubtitle(subtitle + 1 >= subStreams.length ? -1 : subtitle + 1); showOsd(); }));

  Player = {
    close: close,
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
      else if (code === KEYS.BACK || code === KEYS.ESC) { if (hiddenNow || paused) return false; hideOsd(); }
      else if (hiddenNow && code === KEYS.LEFT) seekBy(-10);
      else if (hiddenNow && code === KEYS.RIGHT) seekBy(10);
      else if (hiddenNow && code === KEYS.OK) { setPaused(!paused); Nav.focus(playButton); }
      else if (hiddenNow) { showOsd(); Nav.focus(playButton); }
      else { showOsd(); return false; }
      return true;
    }
  };

  api.item(params.id).then(function (it) {
    if (closed) return;
    item = it;
    var source = (it.MediaSources || [])[0];
    if (!source) { fail(); return; }
    sourceId = source.Id;
    var streams = source.MediaStreams || [];
    audioStreams = streams.filter(function (s) { return s.Type === 'Audio'; });
    subStreams = streams.filter(function (s) { return s.Type === 'Subtitle' && TEXT_SUBS.indexOf(String(s.Codec).toLowerCase()) >= 0; });
    showLogo(it);
    osd.querySelector('h2').textContent = it.Type === 'Episode' ? it.SeriesName + ' · S' + it.ParentIndexNumber + ':' + T('O') + it.IndexNumber + ' ' + it.Name : it.Name;
    position = params.fromStart || !it.UserData ? 0 : (it.UserData.PlaybackPositionTicks || 0) / Lib.TICKS;
    document.body.classList.add('playing');
    engine = createEngine(api.streamUrl(it.Id, sourceId), {
      ready: function () {
        if (closed || ready) return;
        ready = true;
        spinner.style.display = 'none';
        var s = settings();
        var a = preferred(audioStreams, s.audio);
        if (a > 0) pickAudio(a); else audioButton.textContent = T('Dźwięk: {0}', trackName(audioStreams, 0, '—'));
        pickSubtitle(preferred(subStreams, s.subtitles));
        report('start');
        reportTimer = setInterval(function () { report('progress'); }, 10000);
        showOsd();
        Nav.focus(playButton);
      },
      time: function (t) {
        position = t;
        var cue = cues.filter(function (c) { return t >= c.start && t <= c.end; });
        var text = cue.map(function (c) { return c.text; }).join('\n');
        if (subs.textContent !== text) subs.textContent = text;
        if (!osd.classList.contains('hidden')) draw();
      },
      buffering: function (on) { spinner.style.display = on ? '' : 'none'; },
      ended: finished,
      error: fail
    });
    engine.start(position);
  }).catch(function (e) { failed(el, e); });
};
