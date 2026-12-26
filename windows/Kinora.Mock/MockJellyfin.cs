using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kinora.Mock;

public record Report(string Path, JsonNode? Body);

/// <summary>Udawany Jellyfin do testów i zrzutów. Dane są zmyślone.</summary>
public sealed class MockJellyfin : IDisposable
{
    readonly HttpListener listener = new();
    readonly JsonArray movies, episodes;
    readonly JsonObject series;
    readonly ConcurrentDictionary<string, bool> favorites = new(), played = new();

    public string Url { get; }
    public ConcurrentQueue<Report> Reports { get; } = new();
    public ConcurrentQueue<string> Requests { get; } = new();
    public bool Offline { get; set; }
    public bool TokenExpired { get; set; }
    public bool AllowDownload { get; set; } = true;
    public bool SupportRange { get; set; } = true;
    public bool ChannelNeedsTranscoding { get; set; }
    public bool HasLiveTv { get; set; } = true;
    /// <summary>Czy użytkownik może zarządzać napisami.</summary>
    public bool AllowSubtitles { get; set; } = true;
    /// <summary>Czy pobranie napisów się udaje; o porażce prawdziwy serwer też milczy.</summary>
    public bool SubtitlesArrive { get; set; } = true;
    int subtitleReads = -1;
    /// <summary>Po tylu bajtach strumienia serwer zrywa połączenie (raz).</summary>
    public long? CutAfter { get; set; }
    public byte[] Video { get; set; } = [];
    public long ServerPosition { get; set; }
    public DateTimeOffset LastPlayed { get; set; } = DateTimeOffset.UnixEpoch;

    MockJellyfin(int port)
    {
        Url = $"http://localhost:{port}";
        listener.Prefixes.Add(Url + "/");
        var now = DateTimeOffset.UtcNow.ToString("O");
        string[] names = ["Ekspedycja Północ", "Wesoła Łąka", "Mały Żagiel", "Księżycowy Pociąg", "Śnieżna Wyprawa", "Latarnik: Powrót", "Dzielny Borsuk i Zaginiona Latarnia"];
        movies = new JsonArray(names.Select((name, i) => (JsonNode)new JsonObject
        {
            ["Id"] = "m" + i, ["Name"] = name, ["Type"] = "Movie", ["ProductionYear"] = i == 0 ? DateTime.Now.Year : 2010 + i,
            ["RunTimeTicks"] = 99_600_000_000, ["OfficialRating"] = "PL-7", ["DateCreated"] = now, ["CommunityRating"] = 7.9,
            ["ImageTags"] = new JsonObject { ["Primary"] = "x" }, ["BackdropImageTags"] = new JsonArray("x"),
            ["Overview"] = "Załoga misji badawczej wyrusza na nieznaną północ, gdzie odkrywa coś, co może zmienić losy ludzkości.",
            ["Genres"] = new JsonArray("Przygoda", "Sci-Fi"), ["ProductionLocations"] = new JsonArray("Poland"),
            ["People"] = new JsonArray(new JsonObject { ["Id"] = "p1", ["Name"] = "Anna Przykładowa", ["Role"] = "Kapitan", ["Type"] = "Actor" }),
            ["RemoteTrailers"] = new JsonArray(new JsonObject { ["Url"] = "https://youtu.be/aqz-KE-bpKQ" }),
            ["MediaSources"] = new JsonArray(new JsonObject
            {
                ["Id"] = "src", ["Container"] = "mkv", ["Size"] = 0,
                ["MediaStreams"] = new JsonArray(
                    new JsonObject { ["Type"] = "Video", ["Index"] = 0, ["Width"] = 3840, ["VideoRangeType"] = "HDR10Plus" },
                    new JsonObject { ["Type"] = "Audio", ["Index"] = 1, ["Language"] = "pol", ["DisplayTitle"] = "Polski Dolby Atmos" },
                    new JsonObject { ["Type"] = "Subtitle", ["Index"] = 2, ["Codec"] = "subrip", ["Language"] = "pol", ["DisplayTitle"] = "Polski", ["IsExternal"] = true }),
            }),
        }).ToArray());
        series = new JsonObject
        {
            ["Id"] = "s1", ["Name"] = "Testowi Odkrywcy", ["Type"] = "Series", ["ProductionYear"] = 2026, ["DateCreated"] = now,
            ["ImageTags"] = new JsonObject { ["Primary"] = "x" }, ["BackdropImageTags"] = new JsonArray("x"), ["Genres"] = new JsonArray("Komedia"),
            ["Overview"] = "Grupa przyjaciół odkrywa zdolności.", ["CommunityRating"] = 8.7,
        };
        episodes = new JsonArray(new[] { "Niespodziewane moce", "Pierwsza misja", "Rośnie zagrożenie" }.Select((name, i) =>
        {
            var e = (JsonObject)movies[0]!.DeepClone();
            e["Id"] = "e" + i; e["Name"] = name; e["Type"] = "Episode"; e["SeriesId"] = "s1"; e["SeasonId"] = "z1";
            e["SeriesName"] = "Testowi Odkrywcy"; e["ParentIndexNumber"] = 1; e["IndexNumber"] = i + 1; e["RunTimeTicks"] = 27_000_000_000;
            return (JsonNode)e;
        }).ToArray());
        listener.Start();
        _ = Loop();
    }

    public static MockJellyfin Start(int port = 0)
    {
        for (var i = 0; ; i++)
        {
            try { return new MockJellyfin(port != 0 ? port : Random.Shared.Next(20000, 60000)); }
            catch (HttpListenerException) when (port == 0 && i < 20) { }
        }
    }

    public void Dispose() => listener.Close();

    async Task Loop()
    {
        while (listener.IsListening)
        {
            HttpListenerContext context;
            try { context = await listener.GetContextAsync(); } catch { return; }
            _ = Task.Run(async () =>
            {
                try { await Handle(context); }
                catch { try { context.Response.Abort(); } catch { } }
            });
        }
    }

    JsonObject WithUser(JsonNode source, long? position = null)
    {
        var item = (JsonObject)source.DeepClone();
        var id = (string)item["Id"]!;
        item["UserData"] = new JsonObject
        {
            ["PlaybackPositionTicks"] = position ?? (id == "m0" ? ServerPosition : 0), ["IsFavorite"] = favorites.ContainsKey(id),
            ["Played"] = played.ContainsKey(id), ["LastPlayedDate"] = LastPlayed.ToString("O"),
        };
        // Pobrane napisy widać dopiero przy drugim odczycie, a stara ścieżka zmienia wtedy numer.
        if (id == "m0" && subtitleReads >= 0 && ++subtitleReads >= 2)
        {
            var streams = (JsonArray)item["MediaSources"]![0]!["MediaStreams"]!;
            streams[2]!["Index"] = 3;
            streams.Insert(2, new JsonObject { ["Type"] = "Subtitle", ["Index"] = 2, ["Codec"] = "subrip", ["Language"] = "pol", ["DisplayTitle"] = "Polski pobrany", ["IsExternal"] = true, ["Path"] = "/filmy/m0.pol.1.srt" });
        }
        return item;
    }

    static JsonObject ListOf(IEnumerable<JsonNode> items)
    {
        var array = new JsonArray(items.ToArray());
        return new JsonObject { ["TotalRecordCount"] = array.Count, ["Items"] = array };
    }

    async Task Handle(HttpListenerContext c)
    {
        var (req, res) = (c.Request, c.Response);
        var p = req.Url!.AbsolutePath.Trim('/');
        var q = req.QueryString;
        Requests.Enqueue(req.HttpMethod + " " + req.Url.PathAndQuery);
        if (Offline) { res.Abort(); return; }
        var body = req.HasEntityBody ? await new StreamReader(req.InputStream).ReadToEndAsync() : "";

        async Task Bytes(byte[] data, string type) { res.ContentType = type; res.ContentLength64 = data.Length; await res.OutputStream.WriteAsync(data); res.Close(); }
        Task Send(JsonNode node) => Bytes(Encoding.UTF8.GetBytes(node.ToJsonString()), "application/json");
        void Status(int code) { res.StatusCode = code; res.Close(); }

        if (p == "System/Info/Public") { await Send(new JsonObject { ["Id"] = "mock", ["Version"] = "10.11", ["ServerName"] = "Domowe kino" }); return; }
        if (p == "Users/Public") { await Send(new JsonArray()); return; }
        if (p == "Users/AuthenticateByName")
        {
            if ((string?)JsonNode.Parse(body)!["Pw"] != "test1234") { Status(401); return; }
            await Send(new JsonObject { ["AccessToken"] = "tajny-token", ["User"] = new JsonObject { ["Id"] = "u", ["Name"] = "Mateusz" } });
            return;
        }
        if (p.Contains("/Images/")) { await Bytes(Picture(p), "image/png"); return; }
        if (p == "QuickConnect/Initiate") { await Send(new JsonObject { ["Secret"] = "s", ["Code"] = "123456" }); return; }
        if (p == "QuickConnect/Connect") { await Send(new JsonObject { ["Secret"] = "s", ["Authenticated"] = false }); return; }
        if (TokenExpired || !(req.Headers["Authorization"] ?? "").Contains("tajny-token")) { Status(401); return; }

        if (p.EndsWith("/LocalTrailers")) { await Send(new JsonArray()); return; }
        if (p.Contains("/RemoteSearch/Subtitles/"))
        {
            if (!AllowSubtitles) { Status(403); return; }
            if (req.HttpMethod == "POST") { if (SubtitlesArrive) subtitleReads = 0; Status(204); return; }
            await Send(p.EndsWith("/pol") ? new JsonArray(
                new JsonObject { ["Id"] = "a", ["Name"] = "Ekspedycja.Polnoc.HDTV", ["DownloadCount"] = 870 },
                new JsonObject { ["Id"] = "b", ["Name"] = "Ekspedycja.Polnoc.WEB-DL", ["DownloadCount"] = 12430, ["IsHashMatch"] = false },
                new JsonObject { ["Id"] = "srt-pol/1 2", ["Name"] = "Ekspedycja.Polnoc.1080p.BluRay", ["DownloadCount"] = null, ["IsHashMatch"] = true }) : new JsonArray());
            return;
        }
        if (p.Contains("/Subtitles/")) { await Bytes("1\r\n00:00:00,000 --> 00:09:00,000\r\nTo są napisy testowe\r\n"u8.ToArray(), "text/plain"); return; }
        if (p.EndsWith("/stream") || p.EndsWith("/Download") || p == "live.ts") { await Stream(req, res); return; }
        if (p.StartsWith("Sessions/")) { Reports.Enqueue(new Report(p, body == "" ? null : JsonNode.Parse(body))); Status(204); return; }

        IEnumerable<JsonNode> all = [.. movies!, series, .. episodes!];
        var last = p[(p.LastIndexOf('/') + 1)..];
        if (p.StartsWith("UserFavoriteItems/")) { if (req.HttpMethod == "DELETE") favorites.TryRemove(last, out _); else favorites[last] = true; await Send(new JsonObject()); return; }
        if (p.StartsWith("UserPlayedItems/")) { if (req.HttpMethod == "DELETE") played.TryRemove(last, out _); else played[last] = true; await Send(new JsonObject()); return; }
        if (p.StartsWith("UserItems/") && p.EndsWith("/UserData"))
        {
            if (req.HttpMethod == "POST") { ServerPosition = (long)JsonNode.Parse(body)!["PlaybackPositionTicks"]!; LastPlayed = DateTimeOffset.UtcNow; }
            await Send(new JsonObject { ["PlaybackPositionTicks"] = ServerPosition, ["LastPlayedDate"] = LastPlayed.ToString("O") });
            return;
        }
        if (p == "Items/PlaybackInfo" || p.EndsWith("/PlaybackInfo"))
        {
            await Send(new JsonObject
            {
                ["PlaySessionId"] = "ps",
                ["MediaSources"] = new JsonArray(new JsonObject
                {
                    ["Id"] = "live", ["Path"] = "http://tuner.invalid/1.ts", ["LiveStreamId"] = "ls", ["Container"] = "ts",
                    ["SupportsDirectPlay"] = false, ["SupportsDirectStream"] = !ChannelNeedsTranscoding, ["SupportsTranscoding"] = true,
                }),
            });
            return;
        }
        if (p == "LiveStreams/Close") { Status(204); return; }

        switch (p)
        {
            case "Users/Me":
                await Send(new JsonObject { ["Id"] = "u", ["Name"] = "Mateusz", ["Policy"] = new JsonObject { ["EnableContentDownloading"] = AllowDownload, ["EnableLiveTvAccess"] = true } });
                return;
            case "UserViews":
                string[][] views = [["v1", "Filmy", "movies"], ["v2", "Seriale", "tvshows"], ["v3", "Bajki", "movies"], ["v4", "Anime", "tvshows"], ["v5", "Dokumenty", "movies"], ["v6", "Muzyka", "music"]];
                await Send(ListOf(views.Select(v => (JsonNode)new JsonObject { ["Id"] = v[0], ["Name"] = v[1], ["Type"] = "CollectionFolder", ["CollectionType"] = v[2] })));
                return;
            case "LiveTv/Channels":
                string[] channels = ["Kanał Pierwszy", "Kanał Drugi"];
                await Send(ListOf(HasLiveTv ? channels.Select((n, i) => (JsonNode)new JsonObject { ["Id"] = "c" + i, ["Name"] = n, ["Type"] = "TvChannel", ["ChannelNumber"] = (i + 1).ToString(), ["CurrentProgram"] = new JsonObject { ["Name"] = "Wiadomości" } }) : []));
                return;
            case "UserItems/Resume": await Send(ListOf([WithUser(movies[1]!, 55_200_000_000), WithUser(movies[3]!, 28_800_000_000)])); return;
            case "Shows/NextUp": await Send(ListOf([WithUser(episodes[0]!)])); return;
            case "Items/Latest": await Send(new JsonArray(movies.Take(6).Append(series).Select(i => (JsonNode)WithUser(i!)).ToArray())); return;
            case "Items/Suggestions": await Send(ListOf(movies.Skip(2).Select(i => WithUser(i!)))); return;
            case "Shows/s1/Seasons": await Send(ListOf([new JsonObject { ["Id"] = "z1", ["Name"] = "Sezon 1", ["Type"] = "Season" }])); return;
            case "Shows/s1/Episodes": await Send(ListOf(episodes.Select(e => WithUser(e!)))); return;
            case "Items":
                var types = (q["includeItemTypes"] ?? "Movie,Series").Split(',');
                var term = (q["searchTerm"] ?? "").ToLowerInvariant();
                IEnumerable<JsonNode> found = types.Contains("Person")
                    ? [new JsonObject { ["Id"] = "p1", ["Name"] = "Anna Przykładowa", ["Type"] = "Person" }]
                    : all.Where(i => types.Contains((string)i["Type"]!)).Select(i => WithUser(i));
                found = found.Where(i => ((string)i["Name"]!).ToLowerInvariant().Contains(term));
                if (q["filters"] == "IsFavorite") found = found.Where(i => favorites.ContainsKey((string)i["Id"]!));
                var hits = found.ToList();
                var start = int.Parse(q["startIndex"] ?? "0");
                var page = ListOf(hits.Skip(start).Take(int.Parse(q["limit"] ?? "100")));
                page["TotalRecordCount"] = hits.Count;
                await Send(page);
                return;
        }
        if (p.EndsWith("/Similar")) { await Send(ListOf(movies.Skip(1).Take(5).Select(i => WithUser(i!)))); return; }
        if (p.StartsWith("Items/") && all.FirstOrDefault(i => (string)i["Id"]! == last) is { } one) { await Send(WithUser(one)); return; }
        Status(404);
    }

    async Task Stream(HttpListenerRequest req, HttpListenerResponse res)
    {
        long from = 0, size = Video.Length;
        if (SupportRange && req.Headers["Range"] is { } range)
        {
            var parts = range["bytes=".Length..].Split('-');
            from = long.Parse(parts[0]);
            if (from >= size) { res.StatusCode = 416; res.Close(); return; }
            var to = parts.Length > 1 && parts[1] != "" ? Math.Min(long.Parse(parts[1]), size - 1) : size - 1;
            res.StatusCode = 206;
            res.AddHeader("Content-Range", $"bytes {from}-{to}/{size}");
            size = to + 1;
        }
        if (SupportRange) res.AddHeader("Accept-Ranges", "bytes");
        res.ContentType = "video/x-matroska";
        res.ContentLength64 = size - from;
        if (req.HttpMethod == "HEAD") { res.Close(); return; }
        for (var at = from; at < size;)
        {
            var n = (int)Math.Min(32768, size - at);
            if (Offline || (CutAfter is { } cut && at - from >= cut)) { CutAfter = null; await Task.Delay(50); res.Abort(); return; }
            await res.OutputStream.WriteAsync(Video.AsMemory((int)at, n));
            await res.OutputStream.FlushAsync();
            at += n;
        }
        res.Close();
    }

    /// <summary>Gradient z kołem: na zrzutach widać kadr i przycięcie obrazka.</summary>
    static byte[] Picture(string path)
    {
        var portrait = path.EndsWith("Primary");
        int w = portrait ? 200 : 640, h = portrait ? 300 : 360;
        var seed = path.Aggregate(7, (a, ch) => (a * 31 + ch) & 0xffffff);
        int r = 40 + seed % 160, g = 30 + seed / 7 % 110, b = 90 + seed / 13 % 150;
        var raw = new MemoryStream();
        for (var y = 0; y < h; y++)
        {
            raw.WriteByte(0);
            for (var x = 0; x < w; x++)
            {
                double dx = x - w * .72, dy = y - h * .4, k = 1 - .75 * y / h;
                if (dx * dx + dy * dy < h * h * .06) k = Math.Min(1.5, k + .6);
                raw.WriteByte((byte)Math.Min(255, r * k)); raw.WriteByte((byte)Math.Min(255, g * k)); raw.WriteByte((byte)Math.Min(255, b * k));
            }
        }
        var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Fastest, true)) z.Write(raw.ToArray());
        var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
        void Chunk(string type, byte[] data)
        {
            var bodyBytes = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            uint crc = ~0u;
            foreach (var v in bodyBytes) { crc ^= v; for (var i = 0; i < 8; i++) crc = (crc >> 1) ^ (0xedb88320 & (uint)-(int)(crc & 1)); }
            png.Write(Big((uint)data.Length)); png.Write(bodyBytes); png.Write(Big(~crc));
        }
        static byte[] Big(uint v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
        Chunk("IHDR", [.. Big((uint)w), .. Big((uint)h), 8, 2, 0, 0, 0]);
        Chunk("IDAT", packed.ToArray());
        Chunk("IEND", []);
        return png.ToArray();
    }
}

public static class Program
{
    /// <summary>Kinora.Mock [port] [plik wideo]</summary>
    public static async Task Main(string[] args)
    {
        var video = args.Length > 1 ? File.ReadAllBytes(args[1]) : TestVideo.Create(30, 640, 360);
        using var server = MockJellyfin.Start(args.Length > 0 ? int.Parse(args[0]) : 18096);
        server.Video = video;
        Console.WriteLine(server.Url);
        await Task.Delay(-1);
    }
}
