namespace Kinora.Tests;

public sealed class ClientTests : IDisposable
{
    readonly MockJellyfin server = MockJellyfin.Start();
    static readonly Device Device = new("Komputer Żaby", "id-1", "0.1.0");
    public void Dispose() => server.Dispose();

    async Task<JellyfinClient> SignIn()
    {
        var profile = await new JellyfinClient(server.Url, Device).Login("Mateusz", "test1234");
        return new JellyfinClient(profile.Server, Device, profile.Token, profile.UserId);
    }

    [Fact]
    public async Task Złe_hasło_daje_401()
        => Assert.Equal(401, (await Assert.ThrowsAsync<HttpError>(() => new JellyfinClient(server.Url, Device).Login("Mateusz", "nie"))).Code);

    [Fact]
    public async Task Szukanie_serwera_zwraca_działający_adres()
    {
        Assert.Equal(server.Url, await JellyfinClient.FindServer(server.Url[7..], Device));
        Assert.Null(await JellyfinClient.FindServer("http://localhost:1", Device));
    }

    [Fact]
    public async Task Znalezione_napisy_zaczynają_się_od_pasujących_do_pliku()
    {
        var api = await SignIn();
        Assert.Equal(["srt-pol/1 2", "b", "a"], (await api.FindSubtitles("m0", "pl")).Select(s => s.Id));
        Assert.Empty(await api.FindSubtitles("m0", "de"));
        Assert.Contains("GET /Items/m0/RemoteSearch/Subtitles/ger", server.Requests);
    }

    [Fact]
    public async Task Pobrane_napisy_są_rozpoznane_mimo_przesuniętych_numerów()
    {
        var api = await SignIn();
        var added = await api.AddSubtitle("m0", "src", "srt-pol/1 2", pause: 1);
        Assert.Equal("Polski pobrany", added!.DisplayTitle);
        Assert.Contains("POST /Items/m0/RemoteSearch/Subtitles/srt-pol%2F1%202", server.Requests);
    }

    [Fact]
    public async Task Napisy_które_się_nie_pojawiły_to_null_a_brak_uprawnienia_to_403()
    {
        var api = await SignIn();
        server.SubtitlesArrive = false;
        Assert.Null(await api.AddSubtitle("m0", "src", "a", tries: 2, pause: 1));
        server.AllowSubtitles = false;
        Assert.Equal(403, (await Assert.ThrowsAsync<HttpError>(() => api.FindSubtitles("m0", "pl"))).Code);
    }

    [Fact]
    public void Nagłówek_ma_tylko_ascii()
    {
        var header = new JellyfinClient("http://s", new Device("Zażółć \"x\", y", "i", "1"), "tok").Authorization;
        Assert.All(header, ch => Assert.InRange(ch, ' ', '~'));
        Assert.Contains("Device=\"Za x y\"", header);
        Assert.EndsWith("Token=\"tok\"", header);
    }

    [Fact]
    public void Film_zawsze_idzie_bez_transkodowania()
        => Assert.Equal("http://s/Videos/a/stream?static=true&mediaSourceId=b", new JellyfinClient("http://s", Device, "t").StreamUrl("a", "b"));

    [Fact]
    public async Task Start_i_szukanie_zwracają_dane()
    {
        var api = await SignIn();
        Assert.Equal(["Filmy", "Seriale", "Bajki", "Anime", "Dokumenty"], (await api.Views()).Select(v => v.Name));
        Assert.Equal("Wesoła Łąka", (await api.Resume())[0].Name);
        Assert.Equal("Mały Żagiel", (await api.Search("żagiel")).Single().Name);
        Assert.Equal("Anna Przykładowa", (await api.SearchPeople("anna")).Single().Name);
        Assert.NotEmpty(await api.PersonItems("p1"));
        Assert.Equal(["Niespodziewane moce", "Pierwsza misja", "Rośnie zagrożenie"], (await api.Episodes("s1", "z1")).Select(e => e.Name));
    }

    [Fact]
    public async Task Ulubione_można_dodać_i_usunąć()
    {
        var api = await SignIn();
        await api.SetFavorite("m1", true);
        Assert.Equal("m1", (await api.Favorites()).Single().Id);
        await api.SetFavorite("m1", false);
        Assert.Empty(await api.Favorites());
    }

    [Fact]
    public async Task Uprawnienie_do_pobierania_pochodzi_z_serwera()
    {
        var api = await SignIn();
        Assert.True(await api.CanDownload());
        server.AllowDownload = false;
        Assert.False(await api.CanDownload());
    }

    [Fact]
    public async Task Kanał_gra_tylko_bez_transkodowania()
    {
        var api = await SignIn();
        var channel = (await api.Channels())[0];
        Assert.Equal("Wiadomości", channel.CurrentProgram!.Name);
        var live = await api.OpenChannel(channel.Id);
        Assert.Contains("static=true", live!.Url);
        Assert.Contains("liveStreamId=ls", live.Url);
        server.ChannelNeedsTranscoding = true;
        Assert.Null(await api.OpenChannel(channel.Id));
    }

    [Fact]
    public async Task Raport_mówi_direct_play()
    {
        var api = await SignIn();
        await api.Report(PlayReport.Progress, "m0", "src", 123, true);
        var report = Assert.Single(server.Reports);
        Assert.Equal("Sessions/Playing/Progress", report.Path);
        Assert.Equal("DirectPlay", (string?)report.Body!["PlayMethod"]);
        Assert.Equal(123, (long)report.Body["PositionTicks"]!);
    }
}
