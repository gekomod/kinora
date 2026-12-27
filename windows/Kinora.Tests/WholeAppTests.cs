using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Kinora.Tests;

/// <summary>Prawdziwy KINORA.exe (wersja Debug) z atrapą serwera.</summary>
public abstract class RunningApp : IDisposable
{
    protected readonly MockJellyfin server = MockJellyfin.Start();
    protected readonly TempDir dir = new();
    protected Process? app;

    protected void Run(params string[] args)
    {
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "KINORA.exe"));
        foreach (var a in new[] { "--data", dir.Path, "--server", server.Url, "--only", "x", "--silent", "1" }.Concat(args)) start.ArgumentList.Add(a);
        app = Process.Start(start)!;
    }

    public void Dispose()
    {
        if (app is { HasExited: false }) { app.Kill(); app.WaitForExit(); }
        server.Dispose();
        dir.Dispose();
    }

    /// <summary>Bez blokowania wątku: atrapa serwera działa w tym samym procesie i musi jeszcze odpowiedzieć zamykanej aplikacji.</summary>
    protected async Task<bool> Exits(int seconds = 8)
    {
        try { await app!.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(seconds)); return true; }
        catch (TimeoutException) { return false; }
    }

    protected int Count(string path, string item) => server.Reports.Count(r => r.Path == path && (string?)r.Body?["ItemId"] == item);
    protected int Requests(string part) => server.Requests.Count(r => r.Contains(part));

    /// <summary>Wydaje polecenie i zwraca górny margines warstwy odtwarzacza.</summary>
    protected async Task<double> Tell(string command)
    {
        var file = dir.File("polecenie");
        File.WriteAllText(file + ".nowe", command);
        File.Move(file + ".nowe", file);
        await Wait.Until(() => File.Exists(file + ".ok"));
        var answer = File.ReadAllText(file + ".ok");
        Assert.True(double.TryParse(answer, out var margin), answer);
        File.Delete(file + ".ok");
        return margin;
    }

    delegate bool Each(nint window, nint data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each, nint data);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out int process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint window, char[] text, int max);
    [DllImport("user32.dll")] protected static extern bool PostMessage(nint window, uint message, nint w, nint l);

    /// <summary>Okna ze sterowaniem filmem, które naprawdę istnieją.</summary>
    protected List<nint> Overlays() => Windows("KINORA – player");

    protected List<nint> Windows(string title)
    {
        var found = new List<nint>();
        EnumWindows((window, _) =>
        {
            var text = new char[100];
            GetWindowThreadProcessId(window, out var id);
            if (id == app!.Id && new string(text, 0, GetWindowText(window, text, 100)) == title) found.Add(window);
            return true;
        }, 0);
        return found;
    }
}

/// <summary>Podmiana odtwarzacza na następny i wyjście z niego.</summary>
public sealed class WholeAppPlayerTests : RunningApp
{
    void Play(string item) => Run("--play", item, "--control", dir.File("polecenie"));

    [Fact]
    public async Task Napisy_można_znaleźć_i_włączyć_z_menu()
    {
        server.Video = TestVideo.Create(60);
        File.WriteAllText(dir.File("settings.json"), """{"Language":"pl"}""");
        Play("m0");
        await Wait.Until(() => Count("Sessions/Playing", "m0") == 1, 45);
        var shots = Environment.GetEnvironmentVariable("KINORA_SHOTS") ?? dir.Path;
        await Tell("tracks");
        await Tell("menu " + Path.Combine(shots, "napisy-menu.png"));
        await Tell("click Szukaj napisów…");
        await Wait.Until(() => Requests("RemoteSearch/Subtitles/pol") == 1);
        await Task.Delay(500);
        await Tell("menu " + Path.Combine(shots, "napisy-lista.png"));
        await Tell("click Ekspedycja.Polnoc.1080p.BluRay");
        await Wait.Until(() => server.Requests.Any(r => r.StartsWith("POST") && r.Contains("RemoteSearch/Subtitles/srt-pol")));
        // Stara ścieżka ma ten numer od początku, więc drugi odczyt to nowe napisy.
        await Wait.Until(() => Requests("/Subtitles/2/Stream.srt") == 2);
    }

    [Fact]
    public async Task Następny_odcinek_w_trakcie_zamyka_poprzedni()
    {
        server.Video = TestVideo.Create(30);
        Play("e0");
        await Wait.Until(() => Count("Sessions/Playing", "e0") == 1, 45);
        await Wait.Until(() => Requests("Shows/s1/Episodes") > 0);
        await Task.Delay(300);
        await Tell("next");
        await Wait.Until(() => Count("Sessions/Playing", "e1") == 1);
        await Task.Delay(500);
        Assert.Equal(1, Count("Sessions/Playing/Stopped", "e0"));
        Assert.Single(Overlays());
        await Tell("leave");
        await Task.Delay(500);
        Assert.Empty(Overlays());
    }

    [Fact]
    public async Task Następny_odcinek_na_pełnym_ekranie_nie_ma_paska_u_góry()
    {
        server.Video = TestVideo.Create(6);
        Play("e0");
        await Wait.Until(() => Count("Sessions/Playing", "e0") == 1, 45);
        Assert.Equal(0, await Tell("full"));
        await Wait.Until(() => Count("Sessions/Playing", "e1") == 1, 20);
        Assert.Equal(0, await Tell("stan"));
        Assert.Single(Overlays());
    }

    [Fact]
    public async Task Wygaszacz_nie_włącza_się_w_czasie_filmu_tylko_na_pauzie()
    {
        server.Video = TestVideo.Create(40);
        Run("--play", "m0", "--control", dir.File("polecenie"), "--saver", "3");
        await Wait.Until(() => Count("Sessions/Playing", "m0") == 1, 45);
        await Task.Delay(8000);
        Assert.Empty(Windows("KINORA – screensaver"));
        await Tell("pause");
        await Wait.Until(() => Windows("KINORA – screensaver").Count == 1, 20);
        PostMessage(Windows("KINORA – screensaver").Single(), 0x100, 0x20, 0);
        await Wait.Until(() => Windows("KINORA – screensaver").Count == 0);
    }

    [Fact]
    public async Task Ponowna_próba_zamyka_okno_z_błędem()
    {
        server.Video = new byte[5000];
        Play("m0");
        await Wait.Until(() => Requests("Videos/m0/stream") > 0, 45);
        await Task.Delay(1500);
        var before = Requests("Videos/m0/stream");
        await Tell("retry");
        await Wait.Until(() => Requests("Videos/m0/stream") > before);
        await Task.Delay(300);
        Assert.Single(Overlays());
    }

    [Fact]
    public async Task Alt_F4_na_sterowaniu_zamyka_aplikację()
    {
        server.Video = TestVideo.Create(20);
        Play("m0");
        await Wait.Until(() => Count("Sessions/Playing", "m0") == 1, 45);
        PostMessage(Overlays().Single(), 0x112, 0xF060, 0);
        Assert.True(await Exits(), "Aplikacja została bez sterowania");
        Assert.Equal(1, Count("Sessions/Playing/Stopped", "m0"));
    }
}

/// <summary>Serwer trzyma tuner, dopóki nie zamkniemy strumienia.</summary>
public sealed class WholeAppChannelTests : RunningApp
{
    async Task Channel(byte[] video)
    {
        server.Video = video;
        Run("--control", dir.File("polecenie"));
        await Wait.Until(() => Requests("UserViews") > 0, 45);
        await Tell("channel");
    }

    [Fact]
    public async Task Kanał_który_nie_ruszył_zwalnia_tuner_a_ponowna_próba_otwiera_go_od_nowa()
    {
        await Channel(new byte[5000]);
        await Wait.Until(() => Requests("LiveStreams/Close") == 1);
        Assert.Equal(1, Requests("/PlaybackInfo"));
        await Tell("retry");
        await Wait.Until(() => Requests("/PlaybackInfo") == 2);
        await Wait.Until(() => Requests("LiveStreams/Close") == 2);
        Assert.Single(Overlays());
    }

    [Fact]
    public async Task Zamknięcie_okna_zwalnia_tuner()
    {
        await Channel(TestVideo.Create(20));
        await Wait.Until(() => Count("Sessions/Playing", "c0") == 1);
        app!.CloseMainWindow();
        Assert.True(await Exits(), "Aplikacja się nie zamknęła");
        Assert.Equal(1, Requests("LiveStreams/Close"));
    }
}

public sealed class WholeAppTests : RunningApp
{

    [Fact]
    public async Task Koniec_odcinka_wysyła_postęp_i_włącza_następny()
    {
        server.Video = TestVideo.Create(3);
        Run("--play", "e0");
        await Wait.Until(() => Count("Sessions/Playing", "e1") == 1, 45);
        Assert.Equal(1, Count("Sessions/Playing", "e0"));
        var stop = Assert.Single(server.Reports, r => r.Path == "Sessions/Playing/Stopped" && (string?)r.Body?["ItemId"] == "e0");
        Assert.InRange((long)stop.Body!["PositionTicks"]!, 29_000_000, 31_000_000);
    }

    [Fact]
    public async Task Zamknięcie_okna_w_trakcie_filmu_wysyła_zatrzymanie()
    {
        server.Video = TestVideo.Create(20);
        Run("--play", "m0");
        await Wait.Until(() => Count("Sessions/Playing", "m0") == 1, 45);
        await Task.Delay(1500);
        app!.CloseMainWindow();
        Assert.True(await Exits(), "Aplikacja się nie zamknęła");
        var stop = Assert.Single(server.Reports, r => r.Path == "Sessions/Playing/Stopped");
        Assert.True((long)stop.Body!["PositionTicks"]! > 5_000_000);
    }

    [Fact]
    public async Task Wygasła_sesja_prowadzi_do_logowania()
    {
        Run("--expire", dir.File("widok.txt"));
        await Wait.Until(() => File.Exists(dir.File("czekam")), 45);
        server.TokenExpired = true;
        File.Delete(dir.File("czekam"));
        await Wait.Until(() => File.Exists(dir.File("widok.txt")), 15);
        await Task.Delay(200);
        Assert.Equal("LoginView", File.ReadAllText(dir.File("widok.txt")));
    }
}
