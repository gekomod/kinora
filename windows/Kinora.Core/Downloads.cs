using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Kinora.Core;

[JsonConverter(typeof(JsonStringEnumConverter<DownloadState>))]
public enum DownloadState { Queued, Running, Paused, Done, Failed }

public record SubtitleFile(string File, string Title);

public class Download
{
    public string ProfileKey { get; set; } = "";
    public Item Item { get; set; } = new();
    public string File { get; set; } = "";
    public List<SubtitleFile> Subtitles { get; set; } = [];
    public string? Poster { get; set; }
    public string? Backdrop { get; set; }
    public DownloadState State { get; set; }
    /// <summary>"space", "network", "denied", "missing" albo "disk".</summary>
    public string? Error { get; set; }
    public long Received { get; set; }
    public long Total { get; set; }
    public long PositionTicks { get; set; }
    public bool Played { get; set; }
    /// <summary>Kiedy zapisano pozycję, której serwer jeszcze nie zna.</summary>
    public DateTimeOffset? PositionAt { get; set; }
}

/// <summary>Kolejka pobierania po jednym pliku. Zdarzenie Changed przychodzi z wątku w tle.</summary>
public sealed partial class DownloadManager : IDisposable
{
    readonly string dataDir, listPath;
    readonly Func<string> targetDir;
    readonly List<Download> list;
    readonly Dictionary<string, JellyfinClient> clients = [];
    readonly object gate = new();
    CancellationTokenSource? current;
    Download? running;
    bool disposed;

    public event Action? Changed;
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(3);
    public Func<string, long> FreeSpace { get; set; } = file =>
        GetDiskFreeSpaceEx(Path.GetDirectoryName(Path.GetFullPath(file))!, out var free, 0, 0) ? free : long.MaxValue;

    /// <summary>DriveInfo nie zna folderów sieciowych.</summary>
    [DllImport("kernel32.dll", EntryPoint = "GetDiskFreeSpaceExW", CharSet = CharSet.Unicode)]
    static extern bool GetDiskFreeSpaceEx(string dir, out long free, nint total, nint totalFree);

    public DownloadManager(string dataDir, Func<string> targetDir)
    {
        (this.dataDir, this.targetDir) = (dataDir, targetDir);
        listPath = Path.Combine(dataDir, "downloads.json");
        list = JsonFile.Load(listPath, () => new List<Download>());
        foreach (var d in list.Where(d => d.State == DownloadState.Running)) d.State = DownloadState.Queued;
    }

    public List<Download> For(Profile p) { lock (gate) return [.. list.Where(d => d.ProfileKey == p.Key)]; }
    public Download? Find(Profile p, string itemId) { lock (gate) return list.FirstOrDefault(d => d.ProfileKey == p.Key && d.Item.Id == itemId); }

    void Update(Action change)
    {
        lock (gate) { change(); JsonFile.Save(listPath, list); }
        Changed?.Invoke();
    }

    /// <summary>Po zalogowaniu profilu rusza to, co zostało w jego kolejce.</summary>
    public void Attach(JellyfinClient api, Profile profile)
    {
        lock (gate) clients[profile.Key] = api;
        Next();
    }

    public void Add(JellyfinClient api, Profile profile, Item item)
    {
        lock (gate)
        {
            clients[profile.Key] = api;
            if (list.Any(d => d.ProfileKey == profile.Key && d.Item.Id == item.Id)) return;
        }
        var name = item.Type == "Episode"
            ? $"{item.SeriesName} S{item.ParentIndexNumber ?? 0:00}E{item.IndexNumber ?? 0:00} {item.Name}"
            : item.ProductionYear is { } year ? $"{item.Name} ({year})" : item.Name;
        var container = item.MediaSources.FirstOrDefault()?.Container?.Split(',')[0] ?? "";
        var extension = Extension().IsMatch(container) ? container.ToLowerInvariant() : "mkv";
        Update(() =>
        {
            var path = Path.Combine(targetDir(), SafeName(name));
            var file = $"{path}.{extension}";
            for (var i = 2; File.Exists(file) || File.Exists(file + ".part") || list.Any(d => d.File.Equals(file, StringComparison.OrdinalIgnoreCase)); i++) file = $"{path} ({i}).{extension}";
            list.Add(new Download { ProfileKey = profile.Key, Item = item, File = file, PositionTicks = item.UserData.PlaybackPositionTicks });
        });
        Next();
    }

    [GeneratedRegex("^[A-Za-z0-9]{2,5}$")] private static partial Regex Extension();
    [GeneratedRegex(@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)", RegexOptions.IgnoreCase)] private static partial Regex Reserved();

    public static string SafeName(string title)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var name = Regex.Replace(string.Concat(title.Select(c => invalid.Contains(c) ? ' ' : c)), @"\s+", " ").Trim();
        if (name.Length > 100) name = name[..100];
        name = name.TrimEnd('.', ' ');
        if (name == "") return "film";
        return Reserved().IsMatch(name) ? "_" + name : name;
    }

    public void Pause(Download d)
    {
        Update(() => { if (d.State is DownloadState.Queued or DownloadState.Running) d.State = DownloadState.Paused; });
        Stop(d);
    }

    public void Resume(Download d)
    {
        Update(() => { if (d.State is DownloadState.Paused or DownloadState.Failed) (d.State, d.Error) = (DownloadState.Queued, null); });
        Next();
    }

    void Stop(Download d) { lock (gate) if (running == d) current?.Cancel(); }

    public void Remove(Download d)
    {
        Update(() => list.Remove(d));
        Stop(d);
        Delete(d);
    }

    static void Delete(Download d)
    {
        foreach (var file in d.Subtitles.Select(s => s.File).Concat([d.File, d.File + ".part", d.Poster, d.Backdrop]).OfType<string>())
            try { File.Delete(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    void Next()
    {
        Download d; JellyfinClient api; CancellationTokenSource source;
        lock (gate)
        {
            if (disposed || running != null) return;
            if (list.FirstOrDefault(x => x.State == DownloadState.Queued && clients.ContainsKey(x.ProfileKey)) is not { } next) return;
            running = d = next;
            current = source = new CancellationTokenSource();
            api = clients[d.ProfileKey];
            d.State = DownloadState.Running;
        }
        Changed?.Invoke();
        _ = Task.Run(async () =>
        {
            string? error = null;
            try { await Fetch(d, api, source.Token); }
            catch (OperationCanceledException) when (source.IsCancellationRequested) { }
            catch (HttpError e) { error = e.Code is 401 or 403 ? "denied" : e.Code == 404 ? "missing" : "network"; }
            catch (NoSpace) { error = "space"; }
            catch (NetworkLost) { error = "network"; }
            catch (Exception) { error = "disk"; }
            if (disposed) return;
            bool removed;
            lock (gate) removed = !list.Contains(d);
            // Usunięty w trakcie: plik był jeszcze otwarty, gdy Remove próbowało go skasować.
            if (removed) Delete(d);
            else Update(() =>
            {
                if (error != null) (d.State, d.Error) = (DownloadState.Failed, error);
                else if (!source.IsCancellationRequested) d.State = DownloadState.Done;
            });
            lock (gate) { running = null; current = null; }
            Next();
        });
    }

    class NoSpace : Exception;
    class NetworkLost : Exception;

    async Task Fetch(Download d, JellyfinClient api, CancellationToken cancel)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(d.File)!);
        await Extras(d, api, cancel);
        var part = d.File + ".part";
        for (var failures = 0; ;)
        {
            var before = File.Exists(part) ? new FileInfo(part).Length : 0;
            try
            {
                if (await FetchPart(d, api, part, before, cancel)) break;
            }
            catch (Exception e) when (!cancel.IsCancellationRequested && e is HttpRequestException or OperationCanceledException or HttpIOException) { cancel.ThrowIfCancellationRequested(); }
            catch (HttpError e) when (e.Code >= 500) { }
            // Liczymy tylko próby, które nic nie dały.
            failures = File.Exists(part) && new FileInfo(part).Length > before ? 0 : failures + 1;
            if (failures >= 5) throw new NetworkLost();
            await Task.Delay(RetryDelay, cancel);
        }
        File.Move(part, d.File, true);
    }

    /// <summary>Zwraca true, gdy plik jest cały.</summary>
    async Task<bool> FetchPart(Download d, JellyfinClient api, string part, long from, CancellationToken cancel)
    {
        using var request = api.Request(HttpMethod.Get, api.DownloadUrl(d.Item.Id));
        if (from > 0) request.Headers.Range = new(from, null);
        using var response = await JellyfinClient.DefaultHttp.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel);
        var range = response.Content.Headers.ContentRange;
        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && from > 0)
        {
            if (from == range?.Length || from == d.Total) return true;
            File.Delete(part);
            return false;
        }
        if (!response.IsSuccessStatusCode) throw new HttpError((int)response.StatusCode);
        var resumed = response.StatusCode == HttpStatusCode.PartialContent && range?.From == from;
        var total = resumed ? range!.Length ?? 0 : response.Content.Headers.ContentLength ?? 0;
        // Plik na serwerze został podmieniony: zaczynamy od początku.
        if (resumed && d.Total > 0 && total != d.Total) { File.Delete(part); d.Total = 0; return false; }
        if (!resumed) from = 0;
        if (total > 0 && total - from > FreeSpace(part)) throw new NoSpace();
        Update(() => (d.Total, d.Received) = (total, from));

        await using var output = new FileStream(part, resumed ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read);
        await using var input = await response.Content.ReadAsStreamAsync(cancel);
        var buffer = new byte[256 * 1024];
        var shown = DateTime.UtcNow;
        while (true)
        {
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            idle.CancelAfter(TimeSpan.FromSeconds(30));
            int n;
            // Zerwanie sieci i błąd dysku to tu ten sam typ wyjątku, więc rozdzielamy je od razu.
            try { n = await input.ReadAsync(buffer, idle.Token); }
            catch (IOException e) { throw new HttpRequestException("Zerwane połączenie", e); }
            if (n == 0) break;
            await output.WriteAsync(buffer.AsMemory(0, n), cancel);
            d.Received += n;
            if ((DateTime.UtcNow - shown).TotalMilliseconds > 500) { shown = DateTime.UtcNow; Changed?.Invoke(); }
        }
        return total == 0 || d.Received == total;
    }

    async Task Extras(Download d, JellyfinClient api, CancellationToken cancel)
    {
        async Task<string?> Save(string? url, string file)
        {
            if (url == null) return null;
            if (File.Exists(file)) return file;
            try
            {
                using var request = api.Request(HttpMethod.Get, url);
                using var response = await JellyfinClient.DefaultHttp.SendAsync(request, cancel);
                if (!response.IsSuccessStatusCode) return null;
                await File.WriteAllBytesAsync(file, await response.Content.ReadAsByteArrayAsync(cancel), cancel);
                return file;
            }
            // Bez plakatu albo napisów film dalej ma sens.
            catch (Exception e) when (!cancel.IsCancellationRequested && e is HttpRequestException or OperationCanceledException) { cancel.ThrowIfCancellationRequested(); return null; }
        }
        var images = Directory.CreateDirectory(Path.Combine(dataDir, "images")).FullName;
        var id = SafeName(d.Item.Id);
        d.Poster = await Save(api.Poster(d.Item), Path.Combine(images, id + "-poster"));
        d.Backdrop = await Save(api.Backdrop(d.Item), Path.Combine(images, id + "-backdrop"));
        if (d.Item.MediaSources.FirstOrDefault() is not { } source) return;
        var subtitles = new List<SubtitleFile>();
        foreach (var s in source.MediaStreams.Where(s => s.Type == "Subtitle" && s.IsExternal))
        {
            var file = $"{Path.ChangeExtension(d.File, null)}.{s.Index}.{SafeName(s.Language ?? "sub")}.{s.SubtitleExtension}";
            if (await Save(api.SubtitleUrl(d.Item.Id, source.Id, s), file) != null) subtitles.Add(new(file, s.DisplayTitle ?? s.Language ?? "sub"));
        }
        lock (gate) d.Subtitles = subtitles;
    }

    public void SavePosition(Download d, long ticks, bool played = false) =>
        Update(() => (d.PositionTicks, d.Played, d.PositionAt) = (ticks, played, DateTimeOffset.UtcNow));

    /// <summary>Wysyła pozycje zapisane bez sieci, chyba że na serwerze jest nowsza.</summary>
    public async Task SyncPositions(JellyfinClient api, Profile profile)
    {
        foreach (var d in For(profile).Where(d => d.PositionAt != null))
        {
            try { await SyncPosition(api, d); }
            // Filmu nie ma już na serwerze, więc nie ma dokąd wysłać pozycji.
            catch (HttpError e) when (e.Code == 404) { Update(() => d.PositionAt = null); }
            // Kłopot z jednym filmem nie zatrzymuje pozostałych; brak sieci i wygasła sesja tak.
            catch (HttpError e) when (e.Code != 401) { }
        }
    }

    async Task SyncPosition(JellyfinClient api, Download d)
    {
        var (ticks, played, at) = (d.PositionTicks, d.Played, d.PositionAt!.Value);
        var remote = (await api.Item(d.Item.Id)).UserData;
        var newer = remote.LastPlayedDate > at;
        if (!newer)
        {
            await api.SetPosition(d.Item.Id, ticks, at);
            if (played) await api.SetPlayed(d.Item.Id, true);
        }
        Update(() =>
        {
            if (newer) (d.PositionTicks, d.Played) = (remote.PlaybackPositionTicks, remote.Played);
            if (d.PositionAt == at) d.PositionAt = null;
        });
    }

    public void Dispose()
    {
        lock (gate) { disposed = true; current?.Cancel(); }
    }
}
