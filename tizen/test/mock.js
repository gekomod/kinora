// Udawany Jellyfin do szybkich testów lokalnych. W CI używany jest prawdziwy serwer.
const http = require('http');
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

function png(r, g, b) {
  const crc = (buf) => { let c = ~0; for (const x of buf) { c ^= x; for (let k = 0; k < 8; k++) c = (c >>> 1) ^ (0xedb88320 & -(c & 1)); } return (~c) >>> 0; };
  const chunk = (type, data) => {
    const body = Buffer.concat([Buffer.from(type), data]), head = Buffer.alloc(4), tail = Buffer.alloc(4);
    head.writeUInt32BE(data.length); tail.writeUInt32BE(crc(body));
    return Buffer.concat([head, body, tail]);
  };
  const ihdr = Buffer.from([0, 0, 0, 8, 0, 0, 0, 8, 8, 2, 0, 0, 0]);
  const row = Buffer.concat([Buffer.from([0]), Buffer.from(Array(8).fill([r, g, b]).flat())]);
  return Buffer.concat([Buffer.from('89504e470d0a1a0a', 'hex'), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(Buffer.concat(Array(8).fill(row)))), chunk('IEND', Buffer.alloc(0))]);
}

const now = new Date().toISOString();
const movies = ['Film Testowy', 'Wesoła Łąka', 'Mały Żagiel', 'Księżycowy Pociąg', 'Śnieżna Wyprawa', 'Big Buck Bunny', 'Dzielny Borsuk i Zaginiona Latarnia'].map((name, i) => ({
  Id: 'm' + i, Name: name, Type: 'Movie', ProductionYear: 2010 + i, RunTimeTicks: 6000000000, OfficialRating: 'PL-7', DateCreated: now,
  ImageTags: { Primary: 'x' }, BackdropImageTags: ['x'], Overview: 'Przygoda, która zaczyna się zwyczajnie.', Genres: ['Animacja', 'Komedia'],
  RemoteTrailers: [{ Url: 'https://youtu.be/aqz-KE-bpKQ' }], UserData: {}, MediaSources: [{ Id: 'src', MediaStreams: [{ Type: 'Video', Index: 0 }, { Type: 'Audio', Index: 1, Language: 'pol', DisplayTitle: 'Polski AAC' }, { Type: 'Subtitle', Index: 2, Codec: 'subrip', Language: 'pol', DisplayTitle: 'Polski' }] }],
}));
const series = { Id: 's1', Name: 'Testowi Odkrywcy', Type: 'Series', ProductionYear: 2026, DateCreated: now, ImageTags: { Primary: 'x' }, BackdropImageTags: ['x'], Genres: ['Komedia'], Overview: 'Grupa przyjaciół odkrywa zdolności.', CommunityRating: 8.7, UserData: {} };
const episodes = ['Niespodziewane moce', 'Pierwsza misja', 'Rośnie zagrożenie'].map((name, i) => ({ ...movies[0], Id: 'e' + i, Name: name, Type: 'Episode', SeriesId: 's1', ParentLogoItemId: 's1', SeasonId: 'z1', SeriesName: series.Name, ParentIndexNumber: 1, IndexNumber: i + 1, UserData: {} }));
const all = [...movies, series, ...episodes];
const list = (Items) => ({ Items, TotalRecordCount: Items.length });
const reports = [];
// Udawane kłopoty: telewizor nie czyta oryginału albo film ma DTS. asked: o co poproszono serwer.
const trouble = { broken: false, dts: false, asked: [], stopped: 0 };

function start(port, video) {
  return new Promise((resolve) => {
    const server = http.createServer((req, res) => {
      const url = new URL(req.url, 'http://x');
      const p = url.pathname.slice(1), q = url.searchParams;
      res.setHeader('Access-Control-Allow-Origin', '*');
      res.setHeader('Access-Control-Allow-Headers', '*');
      res.setHeader('Access-Control-Allow-Methods', '*');
      const send = (body) => { res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(body)); };
      if (req.method === 'OPTIONS') return res.end();
      let m;
      // Tylko pierwszy film ma plik zwiastuna; drugi ma link do YouTube (w teście zastępuje go udawana ramka).
      if (p === 'Items/m0/LocalTrailers') return send([{ Id: 't0', MediaSources: [{ Id: 'src' }] }]);
      if (p.endsWith('/LocalTrailers')) return send([]);
      if (p === 'fake-trailer.html') { res.setHeader('Content-Type', 'text/html'); return res.end('<script>parent.postMessage("kinora:playing","*")</script>'); }
      if (p.includes('/Images/')) { res.setHeader('Content-Type', 'image/png'); const n = (p.charCodeAt(7) * 37) % 100; return res.end(png(30 + n, 100 + n / 2, 120)); }
      if (p.endsWith('.vtt')) return res.end('WEBVTT\n\n00:00.000 --> 09:00.000\nTo są napisy testowe');
      if ((m = /^Items\/(\w+)\/PlaybackInfo$/.exec(p))) {
        let body = '';
        req.on('data', (d) => (body += d));
        return req.on('end', () => { trouble.asked.push(JSON.parse(body)); send({ PlaySessionId: 'p1', MediaSources: [{ TranscodingUrl: '/Videos/' + m[1] + '/stream?transcoded=1' }] }); });
      }
      if (p === 'Videos/ActiveEncodings') { trouble.stopped++; res.statusCode = 204; return res.end(); }
      if (p.endsWith('/stream') && trouble.broken && !q.get('transcoded')) { res.statusCode = 404; return res.end(); }
      if (p.endsWith('/stream')) {
        const size = fs.statSync(video).size, range = /bytes=(\d+)-(\d*)/.exec(req.headers.range || '');
        const from = range ? +range[1] : 0, to = range && range[2] ? +range[2] : size - 1;
        res.writeHead(range ? 206 : 200, { 'Content-Type': video.endsWith('.webm') ? 'video/webm' : 'video/mp4', 'Accept-Ranges': 'bytes', 'Cache-Control': 'no-store', 'Content-Length': to - from + 1, ...(range && { 'Content-Range': `bytes ${from}-${to}/${size}` }) });
        return fs.createReadStream(video, { start: from, end: to }).pipe(res);
      }
      if (p === 'System/Info/Public') return send({ Id: 'mock', Version: '10' });
      if (p === 'Users/AuthenticateByName') {
        let body = '';
        req.on('data', (d) => (body += d));
        return req.on('end', () => { if (JSON.parse(body).Pw !== 'test1234') { res.statusCode = 401; return res.end(); } send({ AccessToken: 't', User: { Id: 'u', Name: 'test' } }); });
      }
      if (p.startsWith('Sessions/')) { reports.push(p); res.statusCode = 204; return res.end(); }
      if (p === 'UserViews') return send(list([{ Id: 'v1', Name: 'Bajki', CollectionType: 'movies' }, { Id: 'v2', Name: 'Seriale', CollectionType: 'tvshows' }]));
      if (p === 'UserItems/Resume') return send(list([{ ...movies[0], UserData: { PlaybackPositionTicks: 1200000000 } }]));
      if (p === 'Shows/NextUp') return send(list([episodes[0]]));
      if (p === 'Items/Latest') return send(q.get('parentId') === 'v2' ? [series] : [...movies.slice(0, 6), series]);
      if (p === 'Items') {
        const types = (q.get('includeItemTypes') || 'Movie,Series').split(',');
        const term = (q.get('searchTerm') || '').toLowerCase();
        let items = all.filter((i) => types.includes(i.Type) && i.Name.toLowerCase().includes(term));
        if (q.get('filters') === 'IsFavorite') items = [];
        return send(list(items));
      }
      if (p === 'Shows/s1/Seasons') return send(list([{ Id: 'z1', Name: 'Sezon 1' }]));
      if (p === 'Shows/s1/Episodes') return send(list(episodes));
      if ((m = /^Items\/(\w+)\/Similar$/.exec(p))) return send(list(movies.slice(1, 6)));
      if ((m = /^Items\/(\w+)$/.exec(p))) {
        const item = all.find((i) => i.Id === m[1]);
        if (!trouble.dts) return send(item);
        return send({ ...item, MediaSources: [{ Id: 'src', MediaStreams: [{ Type: 'Video', Index: 0 }, { Type: 'Audio', Index: 1, Codec: 'dts', Language: 'pol', DisplayTitle: 'Polski DTS' }] }] });
      }
      if (p.startsWith('UserFavoriteItems/')) return send({});
      res.statusCode = 404;
      res.end();
    });
    server.listen(port, () => resolve({ server, reports, trouble }));
  });
}
module.exports = { start };
