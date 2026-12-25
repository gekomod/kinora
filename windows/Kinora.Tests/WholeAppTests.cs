using System.Diagnostics;

namespace Kinora.Tests;

/// <summary>Prawdziwy KINORA.exe (wersja Debug) z atrapą serwera.</summary>
public sealed class WholeAppTests : IDisposable
{
    readonly MockJellyfin server = MockJellyfin.Start();
    readonly TempDir dir = new();
    Process? app;

    void Run(params string[] args)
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

    int Count(string path, string item) => server.Reports.Count(r => r.Path == path && (string?)r.Body?["ItemId"] == item);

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
        Assert.True(app.WaitForExit(8000), "Aplikacja się nie zamknęła");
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
