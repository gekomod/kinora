using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Kinora.Core;

namespace Kinora.App.Player;

record Playable(Item Item, string Url, string? Auth, string SourceId, double Start, IReadOnlyList<(string, string)> Subtitles, Download? Local = null, LiveStream? Live = null, bool Trailer = false);

/// <summary>Obraz z mpv i logika oglądania: postęp, następny odcinek, klawisze.</summary>
class PlayerView : ContentControl, ILayer, IDisposable
{
    static MainWindow Shell => MainWindow.Shell;
    readonly Playable what;
    readonly Session session;
    readonly MpvHost host = new();
    readonly PlayerOverlay overlay;
    readonly DispatcherTimer progress = new() { Interval = TimeSpan.FromSeconds(10) };
    readonly List<(string, string)> added = [];
    bool disposed, muted, fill, wasPaused;
    public Mpv? Mpv { get; private set; }
    public Item? Next { get; private set; }
    public Playable What => what;
    public bool Disposed => disposed;
    public PlayerOverlay Overlay => overlay;

    // ───── Otwieranie

    static async void Guard(Func<Task> open)
    {
        Mouse.OverrideCursor = Cursors.Wait;
        try { await open(); }
        catch (HttpError e) when (e.Code == 401) { Shell.Expired(); }
        catch (Exception e) when (Session.IsNetwork(e)) { Shell.Toast(S.T("errnet")); }
        finally { Mouse.OverrideCursor = null; }
    }

    static void Start(Session session, Playable what)
    {
        // Użytkownik mógł w międzyczasie zmienić profil.
        if (Shell.Session == session) Shell.Play(new PlayerView(session, what));
    }

    public static void OpenLocal(Download d)
    {
        if (!File.Exists(d.File)) { Shell.Toast(S.T("missing")); return; }
        Start(Shell.Session!, Local(d, d.PositionTicks));
    }

    static Playable Local(Download d, long ticks) => new(d.Item, d.File, null, d.Item.MediaSources.FirstOrDefault()?.Id ?? d.Item.Id, ticks / (double)Format.TicksPerSecond,
        [.. d.Subtitles.Where(s => File.Exists(s.File)).Select(s => (s.File, s.Title))], d);

    static async Task<Playable> Prepare(Session session, Item item, long ticks)
    {
        if (Shell.Downloads.Find(session.Profile, item.Id) is { State: DownloadState.Done } d && File.Exists(d.File)) return Local(d, ticks);
        var api = session.Api;
        if (item.MediaSources.Count == 0) item = await api.Item(item.Id);
        var source = item.MediaSources.FirstOrDefault() ?? new MediaSource { Id = item.Id };
        return new(item, api.StreamUrl(item.Id, source.Id), api.PlayerAuthorization, source.Id, ticks / (double)Format.TicksPerSecond,
            [.. source.MediaStreams.Where(s => s.Type == "Subtitle" && s.IsExternal).Select(s => (api.SubtitleUrl(item.Id, source.Id, s), s.DisplayTitle ?? s.Language ?? "sub"))]);
    }

    public static void Open(Item item, long ticks) => Guard(async () => { var s = Shell.Session!; Start(s, await Prepare(s, item, ticks)); });

    /// <summary>Film od miejsca przerwania; serial od kolejnego odcinka.</summary>
    public static void OpenAny(Item item) => Guard(async () =>
    {
        var s = Shell.Session!;
        if (item.Type == "Series")
        {
            var next = await s.Api.NextEpisode(item.Id);
            if (next == null && (await s.Api.Seasons(item.Id)).FirstOrDefault() is { } season) next = (await s.Api.Episodes(item.Id, season.Id)).FirstOrDefault();
            if (next == null) { Shell.Toast(S.T("empty")); return; }
            item = next;
        }
        Start(s, await Prepare(s, item, item.UserData.PlaybackPositionTicks));
    });

    /// <param name="from">Odtwarzacz, w którym użytkownik ponawia próbę.</param>
    public static void OpenChannel(Item channel, PlayerView? from = null) => Guard(async () =>
    {
        var s = Shell.Session!;
        if (await s.Api.OpenChannel(channel.Id) is not { } live) { Shell.Toast(S.T("errchannel")); return; }
        if (Shell.Session != s || from is { disposed: true }) { await s.Api.CloseChannel(live.LiveStreamId); return; }
        Start(s, new(channel, live.Url, s.Api.PlayerAuthorization, live.MediaSourceId, 0, [], Live: live));
    });

    public static void OpenTrailer(Item item, string url) => Start(Shell.Session!, new(item, url, Shell.Session!.Api.PlayerAuthorization, item.Id, 0, [], Trailer: true));

    // ───── Odtwarzanie

    PlayerView(Session session, Playable what)
    {
        (this.session, this.what, fill) = (session, what, Shell.Settings.Fill);
        Focusable = false;
        Background = System.Windows.Media.Brushes.Black;
        Content = new Border { Background = System.Windows.Media.Brushes.Black, Child = host };
        overlay = new PlayerOverlay(this);
        host.Ready += Begin;
        progress.Tick += (_, _) => _ = Report(PlayReport.Progress);
        Loaded += (_, _) => { if (!disposed) overlay.Attach(Shell, this); };
    }

    void Begin(nint window)
    {
        if (disposed || Mpv != null) return;
        try
        {
            var options = Shell.Settings.PlayerOptions(S.Language);
            options["gpu-shader-cache-dir"] = Path.Combine(App.DataDir, "shaders");
            options["volume"] = Shell.Settings.Volume.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
#if DEBUG
            if (Shots.Log != null) options["log-file"] = Shots.Log;
            if (Shots.Silent) (options["vo"], options["ao"]) = ("null", "null");
#endif
            Mpv = new Mpv(window, options, a => Dispatcher.BeginInvoke(a));
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or InvalidOperationException) { overlay.Error(S.T("errmpv")); return; }
        Mpv.Changed += () => { overlay.Sync(); if (Mpv.Loaded && Mpv.Paused != wasPaused) { wasPaused = Mpv.Paused; Awake(!wasPaused); _ = Report(PlayReport.Progress); } };
        Mpv.LoadedFile += () => { Awake(true); _ = Report(PlayReport.Start); progress.Start(); };
        Mpv.Finished += OnFinished;
        Mpv.Failed += () => { progress.Stop(); Awake(false); Stop(); overlay.Error(S.T(Mpv.Loaded ? "errlost" : "errplay")); };
        Mpv.Load(what.Url, what.Start, what.Auth, what.Subtitles);
        _ = FindNext();
    }

    async Task FindNext()
    {
        if (what.Item is not { Type: "Episode", SeriesId: { } series, SeasonId: { } season } || what.Trailer) return;
        try
        {
            var list = await session.Api.Episodes(series, season);
            var i = list.FindIndex(e => e.Id == what.Item.Id);
            Next = i >= 0 && i + 1 < list.Count ? list[i + 1] : null;
            overlay.Sync();
        }
        catch (Exception e) when (Session.IsNetwork(e)) { }
    }

    long Ticks => (long)(Mpv!.Position * Format.TicksPerSecond);

    async Task Report(PlayReport kind)
    {
        if (what.Trailer || Mpv is not { Loaded: true } mpv) return;
        var finished = mpv.Ended && what.Live == null && Mpv.ReachedEnd(mpv.Position, mpv.Duration);
        // Koniec filmu: pozycja równa długości, żeby serwer oznaczył go jako obejrzany.
        var ticks = finished && mpv.Duration > 0 ? (long)(mpv.Duration * Format.TicksPerSecond) : Ticks;
        if (what.Local is { } d) Shell.Downloads.SavePosition(d, finished ? 0 : ticks, finished);
        try
        {
            await session.Api.Report(kind, what.Item.Id, what.SourceId, ticks, mpv.Paused, what.Live?.LiveStreamId).ConfigureAwait(false);
            if (kind == PlayReport.Stop && what.Local != null) await Shell.Downloads.SyncPositions(session.Api, session.Profile).ConfigureAwait(false);
        }
        // Brak sieci nie przerywa oglądania; pobrane filmy wyślą pozycję później.
        catch (Exception e) when (Session.IsNetwork(e)) { }
    }

    /// <summary>Film gra albo dopiero się ładuje; na pauzie i po błędzie nie.</summary>
    public bool Playing => !overlay.Failed && Mpv is not { Paused: true };

    bool stopped;
    /// <summary>Ostatnie zgłoszenie zatrzymania; zamykana aplikacja na nie czeka.</summary>
    public static Task LastStop { get; private set; } = Task.CompletedTask;

    /// <summary>Raz na odtwarzacz: pozycja i zwolnienie tunera, także gdy kanał nie zdążył ruszyć.</summary>
    void Stop()
    {
        if (stopped) return;
        stopped = true;
        LastStop = Send();
        async Task Send()
        {
            await Report(PlayReport.Stop).ConfigureAwait(false);
            if (what.Live != null) await session.Api.CloseChannel(what.Live.LiveStreamId).ConfigureAwait(false);
        }
    }

    void OnFinished()
    {
        progress.Stop();
        Stop();
        if (what.Live != null) { overlay.Error(S.T("errlost")); return; }
        if (Next != null && Shell.Settings.Autoplay) PlayNext(); else Shell.StopPlaying();
    }

    public void PlayNext()
    {
        if (Next is not { } next) return;
        Guard(async () =>
        {
            var ready = await Prepare(session, next, 0);
            if (!disposed) Start(session, ready);
        });
    }

    public void Retry()
    {
        // Strumień kanału jest już zamknięty na serwerze i trzeba go otworzyć od nowa.
        if (what.Live != null) OpenChannel(what.Item, this);
        else Start(session, what with { Start = Mpv?.Position ?? what.Start, Subtitles = [.. what.Subtitles, .. added] });
    }

    // ───── Szukanie napisów

    /// <summary>Szuka serwer, więc tylko dla filmów i odcinków oglądanych z serwera.</summary>
    public bool CanFindSubtitles => what is { Local: null, Live: null, Trailer: false };
    public Task<List<RemoteSubtitle>> FindSubtitles(string language) => session.Api.FindSubtitles(what.Item.Id, language);

    /// <summary>false, gdy napisy nie pojawiły się na serwerze.</summary>
    public async Task<bool> AddSubtitle(RemoteSubtitle found)
    {
        if (await session.Api.AddSubtitle(what.Item.Id, what.SourceId, found.Id) is not { } s) return false;
        var (url, title) = (session.Api.SubtitleUrl(what.Item.Id, what.SourceId, s), s.DisplayTitle ?? s.Language ?? found.Name);
        added.Add((url, title));
        if (!disposed) Mpv?.AddSubtitle(url, title);
        return true;
    }

    // ───── Sterowanie

    public void SeekBy(double seconds) { if (what.Live == null) { Mpv?.Seek(Mpv.Position + seconds); overlay.Wake(); } }
    public bool Fill { get => fill; set { fill = value; Mpv?.Fill(value); overlay.Wake(); } }
    public bool Muted { get => muted; set { muted = value; Mpv?.Mute(value); overlay.Wake(); } }
    public double Volume
    {
        get => Shell.Settings.Volume;
        set { Shell.Settings.Volume = Math.Clamp(value, 0, 100); if (muted) Muted = false; Mpv?.Volume(Shell.Settings.Volume); overlay.Wake(); }
    }

    public bool Key(KeyEventArgs e)
    {
        switch (e.Key)
        {
            case System.Windows.Input.Key.Space or System.Windows.Input.Key.MediaPlayPause: if (!e.IsRepeat) Mpv?.TogglePause(); overlay.Wake(); break;
            case System.Windows.Input.Key.Left: SeekBy(-10); break;
            case System.Windows.Input.Key.Right: SeekBy(10); break;
            case System.Windows.Input.Key.Up: Volume += 5; break;
            case System.Windows.Input.Key.Down: Volume -= 5; break;
            case System.Windows.Input.Key.M: Muted = !Muted; break;
            case System.Windows.Input.Key.F or System.Windows.Input.Key.F11: if (!e.IsRepeat) Shell.Fullscreen = !Shell.Fullscreen; overlay.Wake(); break;
            case System.Windows.Input.Key.Escape: if (Shell.Fullscreen) Shell.Fullscreen = false; else Shell.StopPlaying(); break;
            default: return false;
        }
        return true;
    }

    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
    /// <summary>Podczas filmu ekran nie gaśnie.</summary>
    static void Awake(bool on) => SetThreadExecutionState(on ? 0x80000003 : 0x80000000);

    public void Dispose()
    {
        if (disposed) return;
        Stop();
        disposed = true;
        progress.Stop();
        Awake(false);
        overlay.Close();
        if (Mpv == null) { host.Dispose(); return; }
        // Najpierw mpv, potem jego okno.
        Mpv.Close().ContinueWith(_ => Dispatcher.BeginInvoke(host.Dispose));
    }
}
