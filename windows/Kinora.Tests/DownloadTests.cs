using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Kinora.Tests;

public sealed class DownloadTests : IDisposable
{
    readonly TempDir data = new(), target = new();
    readonly MockJellyfin server = MockJellyfin.Start();
    readonly Profile profile;
    readonly JellyfinClient api;
    DownloadManager manager;

    public DownloadTests()
    {
        server.Video = new byte[600_000];
        new Random(1).NextBytes(server.Video);
        profile = new Profile(server.Url, "u", "Mateusz", "tajny-token");
        api = new JellyfinClient(server.Url, new("d", "i", "1"), profile.Token, profile.UserId);
        manager = New();
    }

    DownloadManager New() => new(data.Path, () => target.Path) { RetryDelay = TimeSpan.FromMilliseconds(50) };
    public void Dispose() { manager.Dispose(); server.Dispose(); data.Dispose(); target.Dispose(); }

    async Task<Download> Get(string id)
    {
        manager.Add(api, profile, await api.Item(id));
        await Wait.Until(() => manager.Find(profile, id)!.State is DownloadState.Done or DownloadState.Failed);
        return manager.Find(profile, id)!;
    }

    [Fact]
    public async Task Pobrany_film_jest_identyczny_i_ma_napisy()
    {
        var d = await Get("m0");
        Assert.Equal(DownloadState.Done, d.State);
        Assert.Equal(server.Video, File.ReadAllBytes(d.File));
        Assert.Contains("To są napisy", File.ReadAllText(d.Subtitles.Single().File));
        Assert.EndsWith(".mkv", d.File);
        Assert.StartsWith(target.Path, d.File);
        Assert.Equal(d.File, New().Find(profile, "m0")!.File);
    }

    [Fact]
    public async Task Zerwane_połączenie_jest_wznawiane_od_miejsca_przerwania()
    {
        server.CutAfter = 200_000;
        var d = await Get("m0");
        Assert.Equal(DownloadState.Done, d.State);
        Assert.Equal(server.Video, File.ReadAllBytes(d.File));
        Assert.Equal(2, server.Requests.Count(r => r.Contains("/Download")));
    }

    [Fact]
    public async Task Serwer_bez_wznawiania_zaczyna_od_zera()
    {
        server.SupportRange = false;
        server.CutAfter = 200_000;
        var d = await Get("m0");
        Assert.Equal(DownloadState.Done, d.State);
        Assert.Equal(server.Video, File.ReadAllBytes(d.File));
    }

    [Fact]
    public async Task Brak_miejsca_jest_nazwany()
    {
        manager.FreeSpace = _ => 1000;
        var d = await Get("m0");
        Assert.Equal((DownloadState.Failed, "space"), (d.State, d.Error));
    }

    [Fact]
    public async Task Brak_serwera_po_kilku_próbach_kończy_się_błędem()
    {
        var item = await api.Item("m0");
        server.Offline = true;
        manager.Add(api, profile, item);
        await Wait.Until(() => manager.Find(profile, "m0")!.State == DownloadState.Failed);
        Assert.Equal("network", manager.Find(profile, "m0")!.Error);
    }

    [Fact]
    public async Task Usunięcie_kasuje_tylko_pliki_wpisu()
    {
        File.WriteAllText(target.File("cudzy.txt"), "x");
        var d = await Get("m0");
        manager.Remove(d);
        Assert.False(File.Exists(d.File));
        Assert.Equal([target.File("cudzy.txt")], Directory.GetFiles(target.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Dwa_filmy_o_tej_samej_nazwie_nie_nadpisują_się()
    {
        var a = await api.Item("m1");
        var b = await api.Item("m2");
        (b.Name, b.ProductionYear) = (a.Name, a.ProductionYear);
        manager.Add(api, profile, a);
        manager.Add(api, profile, b);
        await Wait.Until(() => manager.For(profile).All(d => d.State == DownloadState.Done));
        Assert.NotEqual(manager.Find(profile, "m1")!.File, manager.Find(profile, "m2")!.File);
    }

    [Fact]
    public async Task Lista_należy_do_profilu()
    {
        await Get("m0");
        Assert.Empty(manager.For(profile with { UserId = "inny" }));
    }

    [Theory]
    [InlineData("Alien: Romulus", "Alien Romulus")]
    [InlineData("CON", "_CON")]
    [InlineData("con.mkv", "_con.mkv")]
    [InlineData("Film.", "Film")]
    [InlineData("a/b\\..\\c", "a b .. c")]
    [InlineData("???", "film")]
    public void Nazwa_pliku_jest_dozwolona_w_windows(string title, string expected) => Assert.Equal(expected, DownloadManager.SafeName(title));

    [Fact]
    public void Długi_tytuł_jest_skracany() => Assert.True(DownloadManager.SafeName(new string('a', 400)).Length <= 100);

    [Fact]
    public async Task Pozycja_z_trybu_offline_trafia_na_serwer()
    {
        var d = await Get("m0");
        manager.SavePosition(d, 555);
        await manager.SyncPositions(api, profile);
        Assert.Equal(555, server.ServerPosition);
    }

    [Fact]
    public async Task Nowsza_pozycja_na_serwerze_wygrywa()
    {
        var d = await Get("m0");
        manager.SavePosition(d, 555);
        (server.ServerPosition, server.LastPlayed) = (999, DateTimeOffset.UtcNow.AddMinutes(5));
        await manager.SyncPositions(api, profile);
        Assert.Equal(999, server.ServerPosition);
        Assert.Equal(999, manager.Find(profile, "m0")!.PositionTicks);
    }

    [Fact]
    public async Task Film_usunięty_z_serwera_nie_blokuje_pozycji_pozostałych()
    {
        manager.Add(api, profile, new Item { Id = "nie-ma", Name = "Stary film", Type = "Movie" });
        await Wait.Until(() => manager.Find(profile, "nie-ma")!.State == DownloadState.Done);
        manager.SavePosition(manager.Find(profile, "nie-ma")!, 111);
        manager.SavePosition(await Get("m0"), 555);
        await manager.SyncPositions(api, profile);
        Assert.Equal(555, server.ServerPosition);
        Assert.Null(manager.Find(profile, "nie-ma")!.PositionAt);
    }

    [Fact]
    public async Task Brak_sieci_zachowuje_pozycję_na_później()
    {
        var d = await Get("m0");
        manager.SavePosition(d, 555);
        server.Offline = true;
        await Assert.ThrowsAnyAsync<Exception>(() => manager.SyncPositions(api, profile));
        Assert.NotNull(d.PositionAt);
    }

    [Fact]
    public void Wolne_miejsce_działa_też_dla_folderu_sieciowego()
    {
        Assert.InRange(manager.FreeSpace(Path.Combine(target.Path, "film.mkv.part")), 1, long.MaxValue - 1);
        // Nieznane miejsce nie może zablokować pobierania.
        Assert.Equal(long.MaxValue, manager.FreeSpace(@"\\localhost\nie-ma-takiego\film.mkv.part"));
    }
}

public sealed class UpdateTests : IDisposable
{
    readonly TempDir dir = new();
    public void Dispose() => dir.Dispose();
    static readonly byte[] Setup = "instalator"u8.ToArray();
    static readonly string Hash = Convert.ToHexStringLower(SHA256.HashData(Setup));

    class Fake(int build, string hash, string url = "https://github.com/gekomod/kinora/releases/download/v0.1.9/Kinora-Windows-Setup.exe") : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c)
        {
            var path = r.RequestUri!.AbsolutePath;
            HttpContent content =
                path.EndsWith("/releases/latest") ? new StringContent($$"""{"tag_name":"v0.1.9","assets":[{"name":"kinora-universal.apk","browser_download_url":"https://github.com/x"},{"name":"windows.json","browser_download_url":"https://github.com/gekomod/kinora/releases/download/v0.1.9/windows.json"},{"name":"Kinora-Windows-Setup.exe","digest":"sha256:{{hash}}","browser_download_url":"{{url}}"}]}""")
                : path.EndsWith("windows.json") ? new StringContent($$"""{"build":{{build}},"version":"0.1.9","sha256":"{{hash}}"}""")
                : new ByteArrayContent(Setup);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }

    [Fact]
    public async Task Nowsza_budowa_jest_proponowana_a_ta_sama_nie()
    {
        using var http = new HttpClient(new Fake(12, Hash));
        Assert.Equal("0.1.9", (await Updates.Check(http, 11))!.Version);
        Assert.Null(await Updates.Check(http, 12));
    }

    [Fact]
    public async Task Adres_spoza_github_jest_odrzucany()
    {
        using var http = new HttpClient(new Fake(12, Hash, "https://zly.example/Kinora-Windows-Setup.exe"));
        Assert.Null(await Updates.Check(http, 1));
    }

    [Fact]
    public async Task Instalator_z_dobrą_sumą_jest_zapisany()
    {
        using var http = new HttpClient(new Fake(12, Hash));
        var file = await Updates.Download(http, (await Updates.Check(http, 1))!, dir.Path, null);
        Assert.Equal(Setup, File.ReadAllBytes(file));
    }

    [Fact]
    public async Task Zła_suma_kasuje_plik()
    {
        using var http = new HttpClient(new Fake(12, new string('0', 64)));
        var update = await Updates.Check(http, 1);
        await Assert.ThrowsAsync<InvalidDataException>(() => Updates.Download(http, update!, dir.Path, null));
        Assert.Empty(Directory.GetFiles(dir.Path));
    }
}
