using System.Collections.Concurrent;
using Kinora.App.Player;

namespace Kinora.Tests;

public sealed class PlayerTests : IDisposable
{
    readonly MockJellyfin server = MockJellyfin.Start();
    readonly JellyfinClient api;
    Mpv? mpv;
    int finished, failed;

    public PlayerTests() => api = new JellyfinClient(server.Url, new("d", "i", "1"), "tajny-token", "u");
    public void Dispose() { mpv?.Close().Wait(5000); server.Dispose(); }

    static readonly Dictionary<string, string> Silent = new() { ["vo"] = "null", ["ao"] = "null" };

    Mpv Open(int seconds, double start = 0, Dictionary<string, string>? more = null, string? auth = null)
    {
        server.Video = TestVideo.Create(seconds);
        var options = new Dictionary<string, string>(Silent);
        foreach (var (k, v) in more ?? []) options[k] = v;
        mpv = new Mpv(0, options, a => a());
        mpv.Finished += () => finished++;
        mpv.Failed += () => failed++;
        mpv.Load(api.StreamUrl("m0", "src"), start, auth ?? api.PlayerAuthorization, []);
        return mpv;
    }

    [Fact]
    public async Task Film_z_serwera_gra_i_kończy_się()
    {
        var p = Open(3);
        await Wait.Until(() => p.Loaded && p.Duration > 0);
        Assert.Equal(3, p.Duration, 1);
        await Wait.Until(() => p.Position > 0.5);
        await Wait.Until(() => finished == 1);
        Assert.Equal(0, failed);
    }

    [Fact]
    public async Task Wznawianie_i_przewijanie()
    {
        var p = Open(60, 20);
        await Wait.Until(() => p.Loaded && p.Position >= 19.5);
        p.TogglePause();
        await Wait.Until(() => p.Paused);
        p.Seek(40);
        Assert.Equal(40, p.Position, 1);
        await Wait.Until(() => !p.Buffering);
        await Task.Delay(300);
        Assert.InRange(p.Position, 39, 41);
    }

    [Fact]
    public async Task Ponowne_otwarcie_strumienia_wymaga_uprawnień()
    {
        Open(3, auth: "MediaBrowser Token=\"zly\"");
        await Wait.Until(() => failed == 1, 30);
        Assert.Equal(0, finished);
    }

    [Fact]
    public async Task Zewnętrzne_napisy_są_na_liście_i_można_je_wyłączyć()
    {
        server.Video = TestVideo.Create(30);
        mpv = new Mpv(0, Silent, a => a());
        mpv.Load(api.StreamUrl("m0", "src"), 0, api.PlayerAuthorization, [(api.Server + "/Videos/m0/src/Subtitles/2/Stream.srt", "Polski")]);
        await Wait.Until(() => mpv.Tracks.Any(t => t.Type == "sub"));
        var sub = mpv.Tracks.Single(t => t.Type == "sub");
        Assert.Equal("Polski", sub.Title);
        mpv.Select("sub", sub.Id);
        await Wait.Until(() => mpv.Tracks.Single(t => t.Type == "sub").Selected);
        mpv.Select("sub", null);
        await Wait.Until(() => !mpv.Tracks.Single(t => t.Type == "sub").Selected);
    }

    [Fact]
    public async Task Napisy_dodane_w_trakcie_filmu_od_razu_się_włączają()
    {
        var p = Open(30, more: new() { ["sid"] = "no" });
        await Wait.Until(() => p.Position > 0.3);
        p.AddSubtitle(api.Server + "/Videos/m0/src/Subtitles/3/Stream.srt", "Pobrane");
        await Wait.Until(() => p.Tracks.Any(t => t is { Type: "sub", Title: "Pobrane", Selected: true }));
        Assert.False(p.Paused);
    }

    [Fact]
    public async Task Zniknięcie_serwera_kończy_się_błędem_i_zna_pozycję()
    {
        // Mały bufor, żeby film nie zdążył wczytać się cały.
        var p = Open(120, more: new() { ["demuxer-max-bytes"] = "300KiB", ["network-timeout"] = "3", ["cache-secs"] = "2", ["stream-buffer-size"] = "64KiB" });
        await Wait.Until(() => p.Position > 0.5);
        server.Offline = true;
        await Wait.Until(() => failed == 1, 40);
        Assert.Equal(0, finished);
        Assert.InRange(p.Position, 0.5, 100);
    }

    [Fact]
    public async Task Plik_który_nie_jest_filmem_daje_błąd()
    {
        var file = Path.GetTempFileName();
        File.WriteAllText(file, "to nie film");
        mpv = new Mpv(0, Silent, a => a());
        mpv.Failed += () => failed++;
        mpv.Load(file, 0, null, []);
        await Wait.Until(() => failed == 1);
        File.Delete(file);
    }

    [Theory]
    [InlineData(100, 95, true)]
    [InlineData(100, 50, false)]
    [InlineData(0, 5, true)]
    public void Koniec_pliku_w_połowie_to_zerwane_połączenie(double duration, double position, bool expected) => Assert.Equal(expected, Mpv.ReachedEnd(position, duration));
}

public class VulkanTests
{
    [Fact]
    public void Bez_sterownika_Vulkan_używana_jest_dołączona_biblioteka()
    {
        using var empty = new TempDir();
        var bundled = Path.Combine(AppContext.BaseDirectory, "vulkan", "vulkan-1.dll");
        Assert.Equal(bundled, Vulkan.Find(empty.Path, AppContext.BaseDirectory));
    }

    [Fact]
    public void Biblioteka_systemu_ma_pierwszeństwo()
    {
        using var system = new TempDir();
        File.WriteAllText(system.File("vulkan-1.dll"), "");
        Assert.Equal(system.File("vulkan-1.dll"), Vulkan.Find(system.Path, AppContext.BaseDirectory));
    }
}
