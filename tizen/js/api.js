// Mały klient Jellyfin, odpowiednik data/Jellyfin.kt z aplikacji na Androida.
var store = {
  get: function (key, fallback) {
    try { var v = localStorage.getItem('kinora.' + key); return v === null ? fallback : JSON.parse(v); } catch (e) { return fallback; }
  },
  set: function (key, value) { try { localStorage.setItem('kinora.' + key, JSON.stringify(value)); } catch (e) { /* brak miejsca */ } }
};

// Ten sam kod działa na Samsungu (Tizen) i LG (webOS).
function tvName() { return window.PalmSystem ? 'LG TV' : 'Samsung TV'; }

function deviceId(userName) {
  var id = store.get('installId');
  if (!id) { id = Date.now().toString(36) + Math.random().toString(36).slice(2, 10); store.set('installId', id); }
  return id + '-' + Lib.pinHash('device', String(userName || '').toLowerCase());
}

function Jellyfin(server, token, userId, userName) {
  this.server = server;
  this.token = token || null;
  this.userId = userId || '';
  this.userName = userName || '';
}

Jellyfin.prototype.url = function (path, query) {
  var parts = [];
  Object.keys(query || {}).forEach(function (k) {
    var v = query[k];
    if (v !== null && v !== undefined && v !== '') parts.push(k + '=' + encodeURIComponent(v));
  });
  return this.server + '/' + path + (parts.length ? '?' + parts.join('&') : '');
};

Jellyfin.prototype.request = function (method, path, query, body, wait) {
  var headers = {
    Authorization: 'MediaBrowser Client="Kinora", Device="' + tvName() + '", DeviceId="' + deviceId(this.userName) +
      '", Version="' + (window.APP_VERSION || '0.1') + '"' + (this.token ? ', Token="' + this.token + '"' : '')
  };
  if (body) headers['Content-Type'] = 'application/json';
  var url = this.url(path, query);
  var timeout = new Promise(function (_, reject) { setTimeout(function () { reject(new Error('timeout')); }, wait || 15000); });
  var call = fetch(url, { method: method, headers: headers, body: body ? JSON.stringify(body) : undefined }).then(function (r) {
    if (!r.ok) { var e = new Error('HTTP ' + r.status); e.status = r.status; throw e; }
    return r.text();
  }).then(function (t) { try { return t ? JSON.parse(t) : null; } catch (e) { return t; } });
  return Promise.race([call, timeout]);
};

Jellyfin.prototype.get = function (path, query) { return this.request('GET', path, query); };
Jellyfin.prototype.items = function (path, query) {
  return this.get(path, Object.assign({ userId: this.userId }, query)).then(function (r) { return r.Items || []; });
};
// Lista bez opakowania w Items (np. LocalTrailers).
Jellyfin.prototype.items0 = function (path) { return this.get(path, { userId: this.userId }); };
Jellyfin.prototype.login = function (name, password) {
  var server = this.server;
  this.userName = name;
  return this.request('POST', 'Users/AuthenticateByName', null, { Username: name, Pw: password }).then(function (r) { return profileOf(server, r); });
};
function profileOf(server, r) {
  return { server: server, userId: r.User.Id, userName: r.User.Name, token: r.AccessToken, imageTag: r.User.PrimaryImageTag || null };
}
// Logowanie kodem: telewizor pokazuje cyfry, a zatwierdza je ktoś już zalogowany.
Jellyfin.prototype.quickStart = function () { return this.request('POST', 'QuickConnect/Initiate', null, {}); };
// Profil po zatwierdzeniu, wcześniej null.
Jellyfin.prototype.quickPoll = function (secret) {
  var self = this;
  return this.get('QuickConnect/Connect', { secret: secret }).then(function (r) {
    if (!r.Authenticated) return null;
    return self.request('POST', 'Users/AuthenticateWithQuickConnect', null, { Secret: secret }).then(function (a) { return profileOf(self.server, a); });
  });
};

var DATES = 'DateCreated,DateLastMediaAdded';
Jellyfin.prototype.views = function () {
  return this.items('UserViews').then(function (list) {
    return list.filter(function (v) { return [undefined, null, 'movies', 'tvshows', 'boxsets', 'homevideos', 'mixed'].indexOf(v.CollectionType) >= 0; });
  });
};
Jellyfin.prototype.resume = function () { return this.items('UserItems/Resume', { mediaTypes: 'Video', limit: 12 }); };
Jellyfin.prototype.nextUp = function () { return this.items('Shows/NextUp', { limit: 16 }); };
Jellyfin.prototype.latest = function (parentId) {
  return this.get('Items/Latest', { userId: this.userId, parentId: parentId, limit: 16, fields: DATES });
};
Jellyfin.prototype.featured = function () {
  return this.items('Items', { recursive: true, includeItemTypes: 'Movie,Series', sortBy: 'Random', imageTypes: 'Backdrop', fields: 'Overview,Genres,RemoteTrailers,OriginalTitle', limit: 6 });
};
Jellyfin.prototype.favorites = function () {
  return this.items('Items', { recursive: true, filters: 'IsFavorite', includeItemTypes: 'Movie,Series,Episode', fields: DATES });
};
Jellyfin.prototype.browse = function (parentId, collectionType, sort, filter, start) {
  var type = collectionType === 'movies' ? 'Movie' : collectionType === 'tvshows' ? 'Series' : parentId ? null : 'Movie,Series';
  return this.get('Items', {
    userId: this.userId, parentId: parentId, sortBy: sort.by, sortOrder: sort.order, recursive: type ? true : null,
    includeItemTypes: type, filters: filter, startIndex: start || 0, limit: 60, fields: DATES
  });
};
// Czołówka odcinka { start, end } w sekundach albo null; błąd i brak tej funkcji na serwerze to też null.
Jellyfin.prototype.intro = function (id) {
  return this.get('MediaSegments/' + id, { includeSegmentTypes: 'Intro' }).then(function (r) {
    var s = r && Array.isArray(r.Items) && r.Items.filter(function (x) { return x.Type === 'Intro' && x.EndTicks > x.StartTicks; })[0];
    return s ? { start: s.StartTicks / Lib.TICKS, end: s.EndTicks / Lib.TICKS } : null;
  }).catch(function () { return null; });
};
// Prośby o tytuły, których nie ma w bibliotece. Serwer bez tej funkcji daje pustą odpowiedź.
function asksOf(r) { return r && Array.isArray(r.Items) ? r : { Enabled: false, Items: [] }; }
function noAsks(e) { if (e.status === 401) throw e; return asksOf(null); }
Jellyfin.prototype.asks = function () { return this.get('Kinora/Requests').then(asksOf).catch(noAsks); };
Jellyfin.prototype.askable = function (term) { return this.get('Kinora/Requests/Search', { searchTerm: term }).then(asksOf).catch(noAsks); };
Jellyfin.prototype.ask = function (item) { return this.request('POST', 'Kinora/Requests', null, { TmdbId: item.TmdbId, Series: item.Series }); };
Jellyfin.prototype.unask = function (id) { return this.request('DELETE', 'Kinora/Requests/' + id); };
Jellyfin.prototype.askPoster = function (item) { return item.Poster ? this.url('Kinora/Posters/' + item.Poster, { ApiKey: this.token }) : null; };
Jellyfin.prototype.search = function (term) {
  return this.items('Items', { searchTerm: term, recursive: true, includeItemTypes: 'Movie,Series,Episode', limit: 40, fields: DATES });
};
Jellyfin.prototype.item = function (id) { return this.get('Items/' + id, { userId: this.userId }); };
Jellyfin.prototype.seasons = function (id) { return this.items('Shows/' + id + '/Seasons'); };
Jellyfin.prototype.episodes = function (id, seasonId) {
  return this.items('Shows/' + id + '/Episodes', { seasonId: seasonId, fields: 'Overview' });
};
Jellyfin.prototype.nextEpisode = function (seriesId) {
  return this.items('Shows/NextUp', { seriesId: seriesId, enableResumable: true, limit: 1 }).then(function (l) { return l[0] || null; });
};
Jellyfin.prototype.similar = function (id) { return this.items('Items/' + id + '/Similar', { limit: 12 }); };
Jellyfin.prototype.setFavorite = function (id, on) { return this.request(on ? 'POST' : 'DELETE', 'UserFavoriteItems/' + id, { userId: this.userId }); };
Jellyfin.prototype.report = function (kind, itemId, sourceId, seconds, paused, session) {
  var path = { start: 'Sessions/Playing', progress: 'Sessions/Playing/Progress', stop: 'Sessions/Playing/Stopped' }[kind];
  return this.request('POST', path, null, {
    ItemId: itemId, MediaSourceId: sourceId, PositionTicks: Math.round(seconds * Lib.TICKS), IsPaused: paused,
    PlayMethod: session ? 'Transcode' : 'DirectPlay', PlaySessionId: session || undefined, CanSeek: true
  });
};
// Strumień HLS przygotowany przez serwer. copyHevc: obraz może zostać bez zmian, przerabiany jest tylko dźwięk.
Jellyfin.prototype.transcode = function (itemId, sourceId, audioIndex, copyHevc) {
  var server = this.server;
  return this.request('POST', 'Items/' + itemId + '/PlaybackInfo', { userId: this.userId }, {
    UserId: this.userId, MediaSourceId: sourceId, AudioStreamIndex: audioIndex, MaxStreamingBitrate: 80000000,
    EnableDirectPlay: false, EnableDirectStream: false, EnableTranscoding: true,
    AllowVideoStreamCopy: true, AllowAudioStreamCopy: true, AutoOpenLiveStream: true,
    DeviceProfile: {
      MaxStreamingBitrate: 80000000,
      TranscodingProfiles: [{
        Type: 'Video', Container: 'ts', Protocol: 'hls', Context: 'Streaming', VideoCodec: copyHevc ? 'h264,hevc' : 'h264',
        AudioCodec: 'aac,ac3', MaxAudioChannels: '6', BreakOnNonKeyFrames: true
      }],
      SubtitleProfiles: [{ Format: 'vtt', Method: 'External' }]
    }
  }).then(function (r) {
    var source = r && r.MediaSources && r.MediaSources[0];
    if (!source || !source.TranscodingUrl) throw new Error('transcoding refused');
    return { url: server + source.TranscodingUrl, session: r.PlaySessionId };
  });
};
Jellyfin.prototype.stopTranscode = function (session) {
  return this.request('DELETE', 'Videos/ActiveEncodings', { deviceId: deviceId(this.userName), playSessionId: session });
};
// Najpierw zawsze oryginalny plik: static=true wyłącza przetwarzanie po stronie serwera.
Jellyfin.prototype.streamUrl = function (itemId, sourceId) {
  return this.url('Videos/' + itemId + '/stream', { static: true, mediaSourceId: sourceId, ApiKey: this.token });
};
Jellyfin.prototype.subtitleUrl = function (itemId, sourceId, index) {
  return this.url('Videos/' + itemId + '/' + sourceId + '/Subtitles/' + index + '/0/Stream.vtt', { ApiKey: this.token });
};
var SUBTITLE_CODES = { pl: 'pol', en: 'eng', de: 'ger' };
// Szuka wtyczka serwera, np. OpenSubtitles.
Jellyfin.prototype.findSubtitles = function (itemId, language) {
  return this.request('GET', 'Items/' + itemId + '/RemoteSearch/Subtitles/' + (SUBTITLE_CODES[language] || 'eng'), null, null, 30000)
    .then(function (list) { return Lib.sortSubtitles(list || []); });
};
// Serwer pobiera napisy i zapisuje je przy filmie. Plik widać dopiero po odświeżeniu w tle, a o nieudanym pobraniu
// serwer nie mówi, więc czekamy na nową ścieżkę: { all: ścieżki, added: nowa } albo null, gdy się nie pojawiła.
Jellyfin.prototype.addSubtitle = function (itemId, sourceId, subtitleId) {
  var api = this, before = null, tries = 20;
  function streams() {
    return api.item(itemId).then(function (it) {
      var sources = it.MediaSources || [];
      var source = sources.filter(function (s) { return s.Id === sourceId; })[0] || sources[0];
      return (source && source.MediaStreams) || [];
    });
  }
  function check() {
    return streams().then(function (all) {
      var added = Lib.newSubtitle(before, all);
      if (added) return { all: all, added: added };
      if (--tries <= 0) return null;
      return new Promise(function (resolve) { setTimeout(resolve, window.SUBTITLE_PAUSE || 1500); }).then(check);
    });
  }
  return streams().then(function (all) {
    before = all;
    return api.request('POST', 'Items/' + itemId + '/RemoteSearch/Subtitles/' + encodeURIComponent(subtitleId), null, null, 30000);
  }).then(check);
};
Jellyfin.prototype.image = function (id, kind, width) {
  return this.url('Items/' + id + '/Images/' + kind, kind === 'Logo' ? { maxWidth: width } : { fillWidth: width, maxWidth: width });
};
Jellyfin.prototype.poster = function (item, width) {
  if (item.ImageTags && item.ImageTags.Primary) return this.image(item.Id, 'Primary', width || 400);
  return item.SeriesId ? this.image(item.SeriesId, 'Primary', width || 400) : null;
};
Jellyfin.prototype.backdrop = function (item) {
  if (item.BackdropImageTags && item.BackdropImageTags.length) return this.image(item.Id, 'Backdrop', 1920);
  return item.ParentBackdropItemId ? this.image(item.ParentBackdropItemId, 'Backdrop', 1920) : null;
};
Jellyfin.prototype.logo = function (item) {
  if (item.ImageTags && item.ImageTags.Logo) return this.image(item.Id, 'Logo', 600);
  return item.ParentLogoItemId ? this.image(item.ParentLogoItemId, 'Logo', 600) : null;
};
Jellyfin.prototype.avatar = function (profile) {
  return profile.imageTag ? this.url('UserImage', { userId: profile.userId, tag: profile.imageTag }) : null;
};

// Pierwszy adres, pod którym odpowiada Jellyfin, albo null.
function findServer(input) {
  return Lib.serverCandidates(input).reduce(function (chain, address) {
    return chain.then(function (found) {
      if (found) return found;
      return new Jellyfin(address).get('System/Info/Public').then(
        function (info) { return info && info.Id ? address : null; },
        function () { return null; });
    });
  }, Promise.resolve(null));
}
