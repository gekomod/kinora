namespace Kinora.Tests;

public sealed class StoreTests : IDisposable
{
    readonly TempDir dir = new();
    public void Dispose() => dir.Dispose();
    static readonly Profile Jan = new("http://s", "u1", "Jan", "tajny-token");

    [Fact]
    public void Profil_wraca_po_ponownym_uruchomieniu_a_token_nie_leży_jawnie()
    {
        new ProfileStore(dir.Path).Save(Jan);
        Assert.Equal(Jan, new ProfileStore(dir.Path).All().Single());
        Assert.All(Directory.GetFiles(dir.Path), f => Assert.DoesNotContain("tajny-token", File.ReadAllText(f)));
    }

    [Fact]
    public void Ponowne_logowanie_nie_dubluje_profilu_i_nie_gubi_pinu()
    {
        var store = new ProfileStore(dir.Path);
        store.Save(Jan.WithPin("1234"));
        store.Save(Jan with { Token = "nowy" });
        var saved = store.All().Single();
        Assert.Equal("nowy", saved.Token);
        Assert.True(saved.PinMatches("1234"));
        Assert.False(saved.PinMatches("0000"));
    }

    [Fact]
    public void Usuwanie_dotyczy_jednego_profilu()
    {
        var store = new ProfileStore(dir.Path);
        store.Save(Jan);
        store.Save(Jan with { UserId = "u2", UserName = "Ola" });
        store.Remove(Jan);
        Assert.Equal("Ola", store.All().Single().UserName);
    }

    [Fact]
    public void Uszkodzone_profile_nie_blokują_startu_i_zostaje_kopia()
    {
        File.WriteAllText(dir.File("profiles.json"), "{zepsute");
        Assert.Empty(new ProfileStore(dir.Path).All());
        Assert.Equal("{zepsute", File.ReadAllText(dir.File("profiles.json.bad")));
    }

    [Fact]
    public void Id_urządzenia_jest_stałe_i_inne_dla_każdego_użytkownika()
    {
        var first = new ProfileStore(dir.Path).Device("Jan").Id;
        Assert.Equal(first, new ProfileStore(dir.Path).Device("jan").Id);
        Assert.NotEqual(first, new ProfileStore(dir.Path).Device("Ola").Id);
    }

    [Fact]
    public void Ustawienia_zapisują_się_i_dają_opcje_odtwarzacza()
    {
        var s = AppSettings.Load(dir.Path);
        Assert.True(s.Autoplay);
        Assert.True(s.CheckUpdates);
        // Bez wyboru dźwięk jest w języku aplikacji, a „jak w pliku” niczego nie narzuca.
        Assert.Equal("pol,pl", s.PlayerOptions("pl")["alang"]);
        s.Audio = "file";
        Assert.Empty(s.PlayerOptions("pl"));
        (s.Audio, s.Subtitles, s.Fill) = ("pl", "no", true);
        s.Save();
        var options = AppSettings.Load(dir.Path).PlayerOptions("en");
        Assert.Equal("pol,pl", options["alang"]);
        Assert.Equal("no", options["sid"]);
        Assert.Equal("1.0", options["panscan"]);
    }

    [Fact]
    public void Strona_główna_pamięta_wybór_i_kolejność()
    {
        var s = AppSettings.Load(dir.Path);
        Assert.Equal(HomeLayout.Default, HomeLayout.Clean(s.Home.GetValueOrDefault("a")));
        var shown = HomeLayout.Toggle(HomeLayout.Clean(null), "foryou");
        shown = HomeLayout.Move(shown, "foryou", -1);
        shown = HomeLayout.Toggle(shown, "tiles");
        s.Home["a"] = shown;
        s.Save();
        s = AppSettings.Load(dir.Path);
        Assert.Equal(["hero", "resume", "foryou", "latest"], HomeLayout.Clean(s.Home["a"]));
        Assert.False(s.Home.ContainsKey("b"));
    }

    [Fact]
    public void Baner_zostaje_na_górze_a_nieznane_sekcje_znikają()
    {
        Assert.Equal(["hero", "latest", "tiles"], HomeLayout.Clean(["latest", "nieznana", "tiles", "hero", "latest"]));
        Assert.Empty(HomeLayout.Clean([]));
        List<string> shown = ["hero", "tiles", "latest"];
        Assert.False(HomeLayout.CanMove(shown, "hero", 1));
        Assert.False(HomeLayout.CanMove(shown, "tiles", -1));
        Assert.False(HomeLayout.CanMove(shown, "latest", 1));
        Assert.Equal(shown, HomeLayout.Move(shown, "tiles", -1));
        Assert.Equal(["hero", "latest", "tiles"], HomeLayout.Toggle(["latest", "tiles"], "hero"));
    }

    [Fact]
    public void Uszkodzone_ustawienia_dają_domyślne()
    {
        File.WriteAllText(dir.File("settings.json"), "???");
        Assert.True(AppSettings.Load(dir.Path).Autoplay);
        Assert.True(File.Exists(dir.File("settings.json.bad")));
    }
}

public class TrailerTests
{
    [Theory]
    [InlineData("https://youtu.be/aqz-KE-bpKQ", "aqz-KE-bpKQ")]
    [InlineData("https://www.youtube.com/watch?v=aqz-KE-bpKQ&t=3", "aqz-KE-bpKQ")]
    [InlineData("https://zly.example/watch?v=aqz-KE-bpKQ", null)]
    [InlineData("https://youtu.be/<script>", null)]
    [InlineData("bzdura", null)]
    public void Id_filmu_z_adresu(string url, string? expected) => Assert.Equal(expected, Trailers.VideoId(url));

    static string Result(string id, string title) => $$$"""{"videoRenderer":{"videoId":"{{{id}}}","x":1,"title":{"runs":[{"text":"{{{title}}}"}]} } }""";

    [Fact]
    public void Wybór_wymaga_całego_tytułu_i_słowa_zwiastun()
    {
        var page = Result("aaaaaaaaaaa", "Mały Żagiel recenzja") + Result("bbbbbbbbbbb", "Żagiel zwiastun") + Result("ccccccccccc", "MAŁY ŻAGIEL - Zwiastun PL");
        Assert.Equal("ccccccccccc", Trailers.Pick(page, ["Mały Żagiel", null]));
        Assert.Null(Trailers.Pick(page, ["Inny Film"]));
        Assert.Null(Trailers.Pick(page, [""]));
    }

    [Fact]
    public async Task Link_z_metadanych_wystarcza()
    {
        using var server = MockJellyfin.Start();
        var api = new JellyfinClient(server.Url, new("d", "i", "1"), "tajny-token", "u");
        var trailer = await Trailers.Find(api, await api.Item("m1"), "pl");
        Assert.Equal("aqz-KE-bpKQ", trailer!.YouTube);
    }
}
