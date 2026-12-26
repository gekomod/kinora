using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Kinora.App.Player;

public record Track(int Id, string Type, string Title, bool Selected);

/// <summary>
/// Cienka otoczka na libmpv. Zdarzenia przychodzą przez post (wątek okna).
/// Polecenia są asynchroniczne: czekanie na mpv w wątku okna mogłoby zakleszczyć okno wideo.
/// </summary>
public sealed partial class Mpv
{
    const string Lib = "libmpv-2";
    [LibraryImport(Lib)] private static partial nint mpv_create();
    [LibraryImport(Lib)] private static partial int mpv_initialize(nint h);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] private static partial int mpv_set_option_string(nint h, string name, string value);
    [LibraryImport(Lib)] private static unsafe partial int mpv_command_async(nint h, ulong id, byte** args);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] private static unsafe partial int mpv_set_property_async(nint h, ulong id, string name, int format, byte** value);
    [LibraryImport(Lib, StringMarshalling = StringMarshalling.Utf8)] private static partial int mpv_observe_property(nint h, ulong id, string name, int format);
    [LibraryImport(Lib)] private static partial nint mpv_wait_event(nint h, double timeout);
    [LibraryImport(Lib)] private static partial void mpv_wakeup(nint h);
    [LibraryImport(Lib)] private static partial void mpv_terminate_destroy(nint h);

    const int FormatString = 1;
    [StructLayout(LayoutKind.Sequential)] struct Event { public int Id; public int Error; public ulong User; public nint Data; }
    [StructLayout(LayoutKind.Sequential)] struct Property { public nint Name; public int Format; public nint Data; }
    [StructLayout(LayoutKind.Sequential)] struct EndFile { public int Reason; public int Error; }

    static Mpv() => Vulkan.Load();

    readonly nint handle;
    readonly Action<Action> post;
    readonly TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly object gate = new();
    volatile bool quitting;
    IReadOnlyList<(string Url, string Title)> subtitles = [];

    public double Position { get; private set; }
    public double Duration { get; private set; }
    public bool Paused { get; private set; }
    public bool Buffering { get; private set; } = true;
    public bool Loaded { get; private set; }
    public bool Ended { get; private set; }
    public List<Track> Tracks { get; private set; } = [];

    public event Action? Changed, LoadedFile, Finished, Failed;

    /// <param name="window">Okno, w którym mpv ma rysować; 0 w testach.</param>
    public Mpv(nint window, IReadOnlyDictionary<string, string> options, Action<Action> post)
    {
        this.post = post;
        handle = mpv_create();
        if (handle == 0) throw new InvalidOperationException("mpv_create");
        var all = new Dictionary<string, string>
        {
            // Najpierw sprzęt, w razie porażki dekodowanie programowe.
            ["vo"] = "gpu-next", ["hwdec"] = "auto-safe", ["target-colorspace-hint"] = "yes",
            ["config"] = "no", ["load-scripts"] = "no", ["ytdl"] = "no", ["osc"] = "no", ["osd-level"] = "0", ["input-default-bindings"] = "no", ["input-vo-keyboard"] = "no", ["input-cursor"] = "no", ["cursor-autohide"] = "no",
            ["tls-verify"] = "yes", ["demuxer-max-bytes"] = "150MiB", ["demuxer-max-back-bytes"] = "50MiB", ["network-timeout"] = "30",
            ["idle"] = "yes", ["keep-open"] = "no", ["sub-auto"] = "no", ["audio-file-auto"] = "no", ["audio-client-name"] = "KINORA", ["sub-font"] = "Segoe UI",
        };
        if (window != 0) all["wid"] = window.ToString(CultureInfo.InvariantCulture);
        foreach (var (k, v) in options) all[k] = v;
        foreach (var (k, v) in all) mpv_set_option_string(handle, k, v);
        var error = mpv_initialize(handle);
        if (error < 0) { mpv_terminate_destroy(handle); throw new InvalidOperationException("mpv_initialize " + error); }
        foreach (var name in new[] { "time-pos", "duration", "pause", "paused-for-cache", "seeking", "track-list" }) mpv_observe_property(handle, 0, name, FormatString);
        new Thread(Loop) { IsBackground = true, Name = "mpv" }.Start();
    }

    public void Load(string url, double start, string? authorization, IReadOnlyList<(string Url, string Title)> subtitles)
    {
        this.subtitles = subtitles;
        Position = start;
        SetProperty("start", Text(start));
        if (authorization != null) SetProperty("http-header-fields", "Authorization: " + authorization);
        Command("loadfile", url);
    }

    static string Text(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    unsafe void Command(params string[] args)
    {
        lock (gate)
        {
            if (quitting) return;
            var pointers = stackalloc byte*[args.Length + 1];
            for (var i = 0; i < args.Length; i++) pointers[i] = (byte*)Marshal.StringToCoTaskMemUTF8(args[i]);
            pointers[args.Length] = null;
            mpv_command_async(handle, 0, pointers);
            for (var i = 0; i < args.Length; i++) Marshal.FreeCoTaskMem((nint)pointers[i]);
        }
    }

    unsafe void SetProperty(string name, string value)
    {
        lock (gate)
        {
            if (quitting) return;
            var text = (byte*)Marshal.StringToCoTaskMemUTF8(value);
            mpv_set_property_async(handle, 0, name, FormatString, &text);
            Marshal.FreeCoTaskMem((nint)text);
        }
    }

    public void TogglePause() => SetPaused(!Paused);
    public void SetPaused(bool on) => SetProperty("pause", on ? "yes" : "no");
    public void Seek(double seconds)
    {
        if (!Loaded) return;
        Position = Duration > 0 ? Math.Clamp(seconds, 0, Math.Max(0, Duration - 1)) : Math.Max(0, seconds);
        Command("seek", Text(Position), "absolute");
    }
    public void Volume(double percent) => SetProperty("volume", Text(percent));
    public void Mute(bool on) => SetProperty("mute", on ? "yes" : "no");
    /// <summary>true: obraz wypełnia ekran (z przycięciem), false: cały kadr.</summary>
    public void Fill(bool on) => SetProperty("panscan", on ? "1" : "0");
    /// <param name="type">"audio" albo "sub"; id null wyłącza.</param>
    public void Select(string type, int? id) => SetProperty(type == "audio" ? "aid" : "sid", id?.ToString() ?? "no");

    /// <summary>Dołącza napisy w trakcie filmu i od razu je włącza.</summary>
    public void AddSubtitle(string url, string title) => Command("sub-add", url, "select", title);

    /// <summary>Zerwane połączenie potrafi wyglądać jak koniec pliku.</summary>
    public static bool ReachedEnd(double position, double duration) => duration <= 0 || position > duration * .9;

    void Loop()
    {
        while (true)
        {
            var e = Marshal.PtrToStructure<Event>(mpv_wait_event(handle, -1));
            if (quitting || e.Id == 1) break;
            switch (e.Id)
            {
                case 22: OnProperty(Marshal.PtrToStructure<Property>(e.Data)); break;
                case 8:
                    foreach (var (url, title) in subtitles) Command("sub-add", url, "auto", title);
                    post(() => { if (quitting) return; Loaded = true; Buffering = false; LoadedFile?.Invoke(); Changed?.Invoke(); });
                    break;
                case 7:
                    var reason = Marshal.PtrToStructure<EndFile>(e.Data).Reason;
                    post(() =>
                    {
                        if (quitting || Ended || reason is not (0 or 4)) return;
                        Ended = true;
                        if (reason == 0 && Loaded && ReachedEnd(Position, Duration)) Finished?.Invoke(); else Failed?.Invoke();
                    });
                    break;
            }
        }
        lock (gate) quitting = true;
        mpv_terminate_destroy(handle);
        closed.SetResult();
    }

    void OnProperty(Property p)
    {
        if (p.Format != FormatString || p.Data == 0) return;
        var name = Marshal.PtrToStringUTF8(p.Name);
        var value = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(p.Data)) ?? "";
        double Number() => double.TryParse(value, CultureInfo.InvariantCulture, out var v) ? v : 0;
        Action? change = name switch
        {
            "time-pos" => () => { if (Loaded && !Ended) Position = Number(); },
            "duration" => () => Duration = Number(),
            "pause" => () => Paused = value == "yes",
            "paused-for-cache" or "seeking" => () => Buffering = value == "yes" || !Loaded,
            "track-list" => Parse(value),
            _ => null,
        };
        if (change != null) post(() => { if (quitting) return; change(); Changed?.Invoke(); });
    }

    Action Parse(string json)
    {
        var list = new List<Track>();
        using var document = JsonDocument.Parse(json);
        foreach (var t in document.RootElement.EnumerateArray())
        {
            string? Get(string key) => t.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            var (id, type) = (t.GetProperty("id").GetInt32(), Get("type") ?? "");
            if (type is not ("audio" or "sub")) continue;
            var title = string.Join(" · ", new[] { Get("lang"), Get("title") }.Where(s => !string.IsNullOrEmpty(s)));
            if (title == "") title = $"#{id} {Get("codec")}";
            list.Add(new Track(id, type, title, t.TryGetProperty("selected", out var s) && s.GetBoolean()));
        }
        return () => Tracks = list;
    }

    /// <summary>Kończy w tle; okno wideo wolno zniszczyć dopiero po zakończeniu.</summary>
    public Task Close()
    {
        lock (gate)
        {
            if (!quitting) { quitting = true; mpv_wakeup(handle); }
        }
        return closed.Task;
    }
}
