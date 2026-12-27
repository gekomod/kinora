const test = require('node:test');
const assert = require('node:assert');
const Lib = require('../js/lib.js');

test('server address without scheme', () => {
  assert.deepStrictEqual(Lib.serverCandidates(' 192.168.1.10 '), [
    'http://192.168.1.10:8096', 'https://192.168.1.10:8920', 'http://192.168.1.10', 'https://192.168.1.10']);
  assert.deepStrictEqual(Lib.serverCandidates('filmy.example.com'), ['https://filmy.example.com', 'http://filmy.example.com']);
  assert.deepStrictEqual(Lib.serverCandidates('https://x.pl/jf/'), ['https://x.pl/jf']);
  assert.deepStrictEqual(Lib.serverCandidates(''), []);
});

test('new badge only for recent unwatched', () => {
  const now = Date.parse('2026-12-25T12:00:00Z');
  const fresh = { DateCreated: '2026-12-20T10:00:00.0000000Z' };
  assert.ok(Lib.isNew(fresh, now));
  assert.ok(!Lib.isNew({ ...fresh, UserData: { Played: true } }, now));
  assert.ok(!Lib.isNew({ DateCreated: '2026-11-01T10:00:00Z' }, now));
  assert.ok(Lib.isNew({ DateCreated: '2026-01-01T10:00:00Z', DateLastMediaAdded: '2026-12-24T10:00:00Z' }, now));
});

test('subtitles and time formats', () => {
  const cues = Lib.parseVtt('WEBVTT\n\n1\n00:00:01.500 --> 00:00:04.000 line:90%\n<i>Cześć</i>\ndrugi wiersz\n\n01:00:00,000 --> 01:00:02,000\n{\\an8}Koniec');
  assert.deepStrictEqual(cues, [{ start: 1.5, end: 4, text: 'Cześć\ndrugi wiersz' }, { start: 3600, end: 3602, text: 'Koniec' }]);
  assert.strictEqual(Lib.formatTime(65), '1:05');
  assert.strictEqual(Lib.formatTime(3700), '1:01:40');
  assert.strictEqual(Lib.ageLabel('PL-7'), '7+');
  assert.strictEqual(Lib.ageLabel('PG-13'), 'PG-13');
  assert.notStrictEqual(Lib.pinHash('u', '1234'), Lib.pinHash('u', '1235'));
});

test('found and downloaded subtitles', () => {
  const found = [{ Id: 'a', DownloadCount: 5 }, { Id: 'b', DownloadCount: 900, IsHashMatch: false }, { Id: 'c', IsHashMatch: true }, { Id: 'd' }];
  assert.deepStrictEqual(Lib.sortSubtitles(found).map((s) => s.Id), ['c', 'b', 'a', 'd']);
  const sub = (Path, Index) => ({ Type: 'Subtitle', IsExternal: true, Path, Index, Codec: 'subrip' });
  const inside = { Type: 'Subtitle', Index: 1 };
  assert.strictEqual(Lib.newSubtitle([inside, sub('/a.srt', 2)], [inside, sub('/a.srt', 3)]), null);
  assert.strictEqual(Lib.newSubtitle([inside, sub('/a.srt', 2)], [inside, sub('/b.srt', 2), sub('/a.srt', 3)]).Path, '/b.srt');
  // Bez ścieżek na dysku liczy się liczba takich samych napisów.
  assert.ok(Lib.newSubtitle([sub(undefined, 2)], [sub(undefined, 2), sub(undefined, 3)]));
});

test('trailer link and search result', () => {
  assert.strictEqual(Lib.youtubeId('https://www.youtube.com/watch?v=aqz-KE-bpKQ'), 'aqz-KE-bpKQ');
  assert.strictEqual(Lib.youtubeId('https://youtu.be/aqz-KE-bpKQ?t=3'), 'aqz-KE-bpKQ');
  assert.strictEqual(Lib.youtubeId('https://example.com/watch?v=aqz-KE-bpKQ'), null);
  const video = (id, title) => `"videoRenderer":{"videoId":"${id}","x":1,"title":{"runs":[{"text":"${title}"}]}}`;
  const page = video('aaaaaaaaaaa', 'Inny film - zwiastun') + video('bbbbbbbbbbb', 'Mały Żagiel - cały film') +
    video('ccccccccccc', 'MAŁY ŻAGIEL \\u0026 przyjaciele | Zwiastun PL');
  assert.strictEqual(Lib.pickTrailer(page, ['Mały Żagiel']), 'ccccccccccc');
  assert.strictEqual(Lib.pickTrailer(page, ['Księżycowy Pociąg']), null);
});

test('audio that a Samsung TV cannot play', () => {
  for (const codec of ['dts', 'DTS', 'truehd', 'mlp']) assert.ok(Lib.needsAudioTranscode(codec), codec);
  for (const codec of ['aac', 'ac3', 'eac3', 'mp3', 'flac', 'opus', undefined]) assert.ok(!Lib.needsAudioTranscode(codec, false, 'mkv'), String(codec));
});

test('uneven DivX and Xvid stutter on a Samsung TV', () => {
  assert.ok(Lib.needsVideoTranscode({ Codec: 'mpeg4', UnevenFrames: true }, false));
  for (const video of [{ Codec: 'mpeg4' }, { Codec: 'h264' }, undefined]) assert.ok(!Lib.needsVideoTranscode(video, false), JSON.stringify(video));
  assert.ok(!Lib.needsVideoTranscode({ Codec: 'mpeg4', UnevenFrames: true }, true), 'LG');
});

test('audio that an LG TV cannot play depends on the file', () => {
  for (const [codec, container] of [['opus', 'mkv'], ['Opus', undefined], ['vorbis', 'mkv'], ['aac', 'avi'], ['eac3', 'avi'], ['dts', 'mkv'], ['truehd', 'mkv']]) assert.ok(Lib.needsAudioTranscode(codec, true, container), codec + ' ' + container);
  for (const [codec, container] of [['opus', 'webm'], ['aac', 'mkv'], ['aac', 'mp4'], ['eac3', 'mkv'], ['ac3', 'avi'], ['mp3', 'avi'], [undefined, undefined]]) assert.ok(!Lib.needsAudioTranscode(codec, true, container), codec + ' ' + container);
});

test('audio track in the wanted language', () => {
  const at = (language, ...streams) => Lib.pickAudio(streams, language);
  assert.strictEqual(at('pl', { Language: 'eng' }, { Language: 'jpn', IsDefault: true }, { Language: 'pol' }), 2);
  assert.strictEqual(at('pl', { Language: 'pl-PL' }, { Language: 'eng' }), 0);
  // Bez oznaczenia języka: po nazwie. Oznaczona ścieżka wygrywa z nazwą.
  assert.strictEqual(at('pl', { DisplayTitle: 'English' }, { Language: 'und', Title: 'Lektor PL' }), 1);
  assert.strictEqual(at('pl', { Title: 'Lektor' }, { Language: 'pol' }), 1);
  assert.strictEqual(at('pl', { Language: 'eng', Title: 'Polish release' }), -1);
  assert.strictEqual(at('pl', { Language: 'pol', Title: 'Audiodeskrypcja' }, { Language: 'pol' }), 1);
  assert.strictEqual(at('pl', { Title: 'Plan B' }, {}), -1);
  assert.strictEqual(at('file', { Language: 'pol' }), -1);
});
