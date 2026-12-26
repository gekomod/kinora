using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Kinora.Core;

public class HttpError(int code) : IOException("HTTP " + code) { public int Code { get; } = code; }
public record Device(string Name, string Id, string Version);
public record LiveStream(string Url, string? LiveStreamId, string MediaSourceId);
public enum PlayReport { Start, Progress, Stop }
public enum Sort { Name, Added, Year, Rating }
public enum Filter { All, Unwatched, Started, Favorite }

public class JellyfinClient(string server, Device device, string? token = null, string userId = "", HttpClient? http = null)
{
    const string Dates = "DateCreated,DateLastMediaAdded";
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = null };

    public static readonly HttpClient DefaultHttp = new(new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(10), AutomaticDecompression = DecompressionMethods.All, PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    }) { Timeout = TimeSpan.FromSeconds(30) };

    readonly HttpClient http = http ?? DefaultHttp;
    public string Server => server;
    public string UserId => userId;
    public string? Token => token;

    public string Authorization
    {
        get
        {
            // Nagłówki HTTP przyjmują tylko ASCII.
            static string Clean(string s) => string.Concat(s.Where(c => c is >= ' ' and <= '~' && c != '"' && c != ','));
            var text = $"MediaBrowser Client=\"Kinora\", Device=\"{Clean(device.Name)}\", DeviceId=\"{Clean(device.Id)}\", Version=\"{Clean(device.Version)}\"";
            return token == null ? text : $"{text}, Token=\"{token}\"";
        }
    }

    /// <summary>Sam token, bez przecinków: mpv traktuje przecinek jako separator nagłówków.</summary>
    public string PlayerAuthorization => $"MediaBrowser Token=\"{token}\"";

    string Url(string path, params (string Key, object? Value)[] query)
    {
        var parts = query.Where(q => q.Value != null).Select(q => q.Key + "=" + Uri.EscapeDataString(q.Value switch { true => "true", false => "false", var v => v!.ToString()! }));
        var text = string.Join("&", parts);
        return text == "" ? $"{server}/{path}" : $"{server}/{path}?{text}";
    }

    public HttpRequestMessage Request(HttpMethod method, string url)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.TryAddWithoutValidation("Authorization", Authorization);
        return request;
    }

    async Task<string> Call(HttpMethod method, string url, object? body = null, CancellationToken cancel = default)
    {
        using var request = Request(method, url);
        if (method == HttpMethod.Post) request.Content = JsonContent.Create(body ?? new { }, options: Json);
        using var response = await http.SendAsync(request, cancel).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new HttpError((int)response.StatusCode);
        return await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
    }

    static T Parse<T>(string text)
    {
        try { return JsonSerializer.Deserialize<T>(text, Json) ?? throw new IOException("Pusta odpowiedź"); }
        catch (JsonException e) { throw new IOException("To nie jest odpowiedź Jellyfin", e); }
    }

    async Task<T> Get<T>(string url, CancellationToken cancel = default) => Parse<T>(await Call(HttpMethod.Get, url, null, cancel).ConfigureAwait(false));
    async Task<List<Item>> Items(string url, CancellationToken cancel = default) => (await Get<ItemList>(url, cancel).ConfigureAwait(false)).Items;

    /// <summary>Pierwszy adres, pod którym odpowiada Jellyfin, albo null.</summary>
    public static async Task<string?> FindServer(string input, Device device, CancellationToken cancel = default)
    {
        foreach (var address in ServerAddress.Candidates(input))
        {
            try
            {
                if ((await new JellyfinClient(address, device).Info(cancel).ConfigureAwait(false)).Id != "") return address;
            }
            catch (Exception) when (!cancel.IsCancellationRequested) { }
        }
        return null;
    }

    public Task<ServerInfo> Info(CancellationToken cancel = default) => Get<ServerInfo>(Url("System/Info/Public"), cancel);

    async Task<Profile> Auth(string path, object body)
    {
        var r = Parse<AuthResult>(await Call(HttpMethod.Post, Url(path), body).ConfigureAwait(false));
        return new Profile(server, r.User.Id, r.User.Name, r.AccessToken, r.User.PrimaryImageTag);
    }

    public Task<Profile> Login(string username, string password) => Auth("Users/AuthenticateByName", new { Username = username, Pw = password });

    public async Task<QuickConnect> QuickConnectStart() => Parse<QuickConnect>(await Call(HttpMethod.Post, Url("QuickConnect/Initiate")).ConfigureAwait(false));

    /// <summary>Zwraca profil, gdy kod został zatwierdzony na innym urządzeniu.</summary>
    public async Task<Profile?> QuickConnectPoll(string secret)
    {
        if (!(await Get<QuickConnect>(Url("QuickConnect/Connect", ("secret", secret))).ConfigureAwait(false)).Authenticated) return null;
        return await Auth("Users/AuthenticateWithQuickConnect", new { Secret = secret }).ConfigureAwait(false);
    }

    public async Task<bool> CanDownload() => (await Get<User>(Url("Users/Me")).ConfigureAwait(false)).Policy?.EnableContentDownloading == true;

    public async Task<List<Item>> Views() => [.. (await Items(Url("UserViews", ("userId", userId))).ConfigureAwait(false)).Where(v => v.IsVideoLibrary)];
    public Task<List<Item>> Suggestions() => Items(Url("Items/Suggestions", ("userId", userId), ("type", "Movie,Series"), ("limit", 20), ("fields", Dates)));

    /// <summary>Pozycje na baner: losowe filmy i seriale, które mają tło.</summary>
    public Task<List<Item>> Featured(int limit = 3) => Items(Url("Items", ("userId", userId), ("recursive", true), ("includeItemTypes", "Movie,Series"),
        ("sortBy", "Random"), ("imageTypes", "Backdrop"), ("fields", "Overview,Genres,RemoteTrailers,OriginalTitle,MediaSources"), ("limit", limit)));

    public Task<List<Item>> Favorites() => Items(Url("Items", ("userId", userId), ("recursive", true), ("filters", "IsFavorite"), ("includeItemTypes", "Movie,Series,Episode")));
    public Task SetFavorite(string id, bool on) => Call(on ? HttpMethod.Post : HttpMethod.Delete, Url("UserFavoriteItems/" + id, ("userId", userId)));
    public Task SetPlayed(string id, bool on) => Call(on ? HttpMethod.Post : HttpMethod.Delete, Url("UserPlayedItems/" + id, ("userId", userId)));

    /// <summary>Odcinek, od którego należy kontynuować serial.</summary>
    public async Task<Item?> NextEpisode(string seriesId) =>
        (await Items(Url("Shows/NextUp", ("userId", userId), ("seriesId", seriesId), ("enableResumable", true), ("limit", 1))).ConfigureAwait(false)).FirstOrDefault();

    public Task<List<Item>> Similar(string id) => Items(Url($"Items/{id}/Similar", ("userId", userId), ("limit", 12)));
    public Task<List<Item>> Resume(int limit = 20) => Items(Url("UserItems/Resume", ("userId", userId), ("mediaTypes", "Video"), ("limit", limit)));
    public Task<List<Item>> NextUp() => Items(Url("Shows/NextUp", ("userId", userId), ("limit", 20)));
    public Task<List<Item>> Latest(string? parentId = null, int limit = 20) => Get<List<Item>>(Url("Items/Latest", ("userId", userId), ("parentId", parentId), ("limit", limit), ("fields", Dates)));

    /// <summary>Przeglądanie biblioteki. Bez parentId to wszystkie filmy i seriale.</summary>
    public Task<ItemList> Browse(string? parentId, string? collectionType, int start = 0, int limit = 60, Sort sort = Sort.Name, Filter filter = Filter.All,
        string search = "", CancellationToken cancel = default)
    {
        var type = collectionType switch
        {
            "movies" => "Movie",
            "tvshows" => "Series",
            _ when parentId == null => "Movie,Series",
            // W folderach i kolekcjach pokazujemy zawartość; przy szukaniu schodzimy głębiej.
            _ => search.Trim() != "" ? "Movie,Series,Video" : null,
        };
        var (by, order) = sort switch
        {
            Sort.Added => ("DateCreated", "Descending"),
            Sort.Year => ("PremiereDate,SortName", "Descending"),
            Sort.Rating => ("CommunityRating,SortName", "Descending"),
            _ => ("SortName", "Ascending"),
        };
        var flag = filter switch { Filter.Unwatched => "IsUnplayed", Filter.Started => "IsResumable", Filter.Favorite => "IsFavorite", _ => null };
        return Get<ItemList>(Url("Items", ("userId", userId), ("parentId", parentId), ("sortBy", by), ("sortOrder", order), ("recursive", type == null ? null : true),
            ("includeItemTypes", type), ("filters", flag), ("searchTerm", search.Trim() == "" ? null : search.Trim()), ("startIndex", start), ("limit", limit), ("fields", Dates)), cancel);
    }

    public Task<List<Item>> Search(string term, CancellationToken cancel = default) =>
        Items(Url("Items", ("userId", userId), ("searchTerm", term), ("recursive", true), ("includeItemTypes", "Movie,Series,Episode"), ("limit", 60)), cancel);
    public Task<List<Item>> SearchPeople(string term, CancellationToken cancel = default) =>
        Items(Url("Items", ("userId", userId), ("searchTerm", term), ("recursive", true), ("includeItemTypes", "Person"), ("limit", 12)), cancel);
    public Task<List<Item>> PersonItems(string personId) =>
        Items(Url("Items", ("userId", userId), ("personIds", personId), ("recursive", true), ("includeItemTypes", "Movie,Series"), ("sortBy", "PremiereDate"), ("sortOrder", "Descending")));

    public Task<Item> Item(string id) => Get<Item>(Url("Items/" + id, ("userId", userId)));
    public Task<List<Item>> Seasons(string seriesId) => Items(Url($"Shows/{seriesId}/Seasons", ("userId", userId)));
    public Task<List<Item>> Episodes(string seriesId, string seasonId) =>
        Items(Url($"Shows/{seriesId}/Episodes", ("userId", userId), ("seasonId", seasonId), ("fields", "Overview,MediaSources")));
    public Task<List<Item>> LocalTrailers(string id) => Get<List<Item>>(Url($"Items/{id}/LocalTrailers", ("userId", userId)));

    public Task<List<Item>> Channels() => Items(Url("LiveTv/Channels", ("userId", userId), ("addCurrentProgram", true), ("limit", 1000)));

    /// <summary>Oryginalny strumień kanału albo null, gdy serwer musiałby transkodować.</summary>
    public async Task<LiveStream?> OpenChannel(string id)
    {
        var text = await Call(HttpMethod.Post, Url($"Items/{id}/PlaybackInfo", ("userId", userId), ("autoOpenLiveStream", true)), new
        {
            UserId = userId, AutoOpenLiveStream = true, EnableDirectPlay = true, EnableDirectStream = true, EnableTranscoding = false,
            DeviceProfile = new { Name = "Kinora", MaxStreamingBitrate = 1_000_000_000, DirectPlayProfiles = new[] { new { Type = "Video" }, new { Type = "Audio" } } },
        }).ConfigureAwait(false);
        var source = Parse<PlaybackInfo>(text).MediaSources?.FirstOrDefault();
        if (source is null) return null;
        if (!source.SupportsDirectPlay && !source.SupportsDirectStream) { await CloseChannel(source.LiveStreamId).ConfigureAwait(false); return null; }
        return new LiveStream(Url($"Videos/{id}/stream", ("static", true), ("mediaSourceId", source.Id), ("liveStreamId", source.LiveStreamId)), source.LiveStreamId, source.Id);
    }

    class PlaybackInfo { public List<MediaSource>? MediaSources { get; set; } }

    public async Task CloseChannel(string? liveStreamId)
    {
        if (liveStreamId != null) try { await Call(HttpMethod.Post, Url("LiveStreams/Close", ("liveStreamId", liveStreamId))).ConfigureAwait(false); } catch (Exception) { }
    }

    /// <summary>Zawsze oryginalny plik: static=true wyłącza jakiekolwiek przetwarzanie po stronie serwera.</summary>
    public string StreamUrl(string itemId, string mediaSourceId) => Url($"Videos/{itemId}/stream", ("static", true), ("mediaSourceId", mediaSourceId));
    public string DownloadUrl(string itemId) => Url($"Items/{itemId}/Download");
    public string SubtitleUrl(string itemId, string mediaSourceId, MediaStream stream) =>
        Url($"Videos/{itemId}/{mediaSourceId}/Subtitles/{stream.Index}/Stream.{stream.SubtitleExtension}");

    /// <summary>Szuka napisów przez wtyczkę serwera. Najpierw pasujące do pliku, potem popularne.</summary>
    /// <param name="language">"pl", "en" albo "de".</param>
    public async Task<List<RemoteSubtitle>> FindSubtitles(string itemId, string language)
    {
        var code = language switch { "pl" => "pol", "de" => "ger", _ => "eng" };
        var found = await Get<List<RemoteSubtitle>>(Url($"Items/{itemId}/RemoteSearch/Subtitles/{code}")).ConfigureAwait(false);
        return [.. found.OrderByDescending(s => s.IsHashMatch == true).ThenByDescending(s => s.DownloadCount ?? 0)];
    }

    /// <summary>
    /// Serwer pobiera napisy i zapisuje je przy filmie. Plik widać dopiero po odświeżeniu w tle, a o nieudanym
    /// pobraniu serwer nie mówi, więc czekamy na nową ścieżkę; null, gdy się nie pojawiła.
    /// </summary>
    public async Task<MediaStream?> AddSubtitle(string itemId, string mediaSourceId, string subtitleId, int tries = 20, int pause = 1500)
    {
        async Task<List<MediaStream>> External()
        {
            var sources = (await Item(itemId).ConfigureAwait(false)).MediaSources;
            var source = sources.FirstOrDefault(s => s.Id == mediaSourceId) ?? sources.FirstOrDefault();
            return [.. (source?.MediaStreams ?? []).Where(s => s.Type == "Subtitle" && s.IsExternal)];
        }
        // Numery ścieżek mogą się przesunąć, więc ich nie porównujemy.
        static (string?, string?, string?, string?) Key(MediaStream s) => (s.Path, s.DisplayTitle, s.Language, s.Codec);
        var before = await External().ConfigureAwait(false);
        await Call(HttpMethod.Post, Url($"Items/{itemId}/RemoteSearch/Subtitles/{Uri.EscapeDataString(subtitleId)}")).ConfigureAwait(false);
        for (var i = 0; i < tries; i++)
        {
            var known = before.Select(Key).ToList();
            if ((await External().ConfigureAwait(false)).FirstOrDefault(s => !known.Remove(Key(s))) is { } added) return added;
            await Task.Delay(pause).ConfigureAwait(false);
        }
        return null;
    }

    public string ImageUrl(string itemId, string kind, int width) => Url($"Items/{itemId}/Images/{kind}", ("maxWidth", width));
    public string? Poster(Item i) => i.ImageTags.ContainsKey("Primary") ? ImageUrl(i.Id, "Primary", 500) : i.SeriesId != null ? ImageUrl(i.SeriesId, "Primary", 500) : null;
    public string? Backdrop(Item i, int width = 1920) => i.BackdropImageTags.Count > 0 ? ImageUrl(i.Id, "Backdrop", width)
        : i.ParentBackdropItemId != null ? ImageUrl(i.ParentBackdropItemId, "Backdrop", width) : null;
    public string? Logo(Item i) => i.ImageTags.ContainsKey("Logo") ? ImageUrl(i.Id, "Logo", 800) : i.ParentLogoItemId != null ? ImageUrl(i.ParentLogoItemId, "Logo", 800) : null;
    public string? Avatar(string user, string? tag) => tag == null ? null : Url("UserImage", ("userId", user), ("tag", tag));

    public Task Report(PlayReport kind, string itemId, string mediaSourceId, long positionTicks, bool paused, string? liveStreamId = null) =>
        Call(HttpMethod.Post, Url(kind switch { PlayReport.Start => "Sessions/Playing", PlayReport.Stop => "Sessions/Playing/Stopped", _ => "Sessions/Playing/Progress" }),
            new { ItemId = itemId, MediaSourceId = mediaSourceId, PositionTicks = positionTicks, IsPaused = paused, PlayMethod = "DirectPlay", CanSeek = liveStreamId == null, LiveStreamId = liveStreamId });

    public async Task SetPosition(string id, long ticks, DateTimeOffset when) =>
        await Call(HttpMethod.Post, Url($"UserItems/{id}/UserData", ("userId", userId)), new { PlaybackPositionTicks = ticks, LastPlayedDate = when }).ConfigureAwait(false);
}
