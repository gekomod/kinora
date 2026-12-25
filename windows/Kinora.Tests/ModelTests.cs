namespace Kinora.Tests;

public class ModelTests
{
    [Theory]
    [InlineData("dom.local:8096/jellyfin/", "http://dom.local:8096/jellyfin")]
    [InlineData(" https://filmy.pl/ ", "https://filmy.pl")]
    [InlineData("", null)]
    [InlineData("http://", null)]
    [InlineData("ftp://filmy.pl", null)]
    [InlineData("to nie adres", null)]
    public void Adres_serwera_jest_porządkowany(string input, string? expected) => Assert.Equal(expected, ServerAddress.Normalize(input));

    [Fact]
    public void Sieć_lokalna_zaczyna_od_portu_jellyfin()
        => Assert.Equal(["http://192.168.1.10:8096", "https://192.168.1.10:8920", "http://192.168.1.10", "https://192.168.1.10"], ServerAddress.Candidates("192.168.1.10"));

    [Fact]
    public void Adres_publiczny_zaczyna_od_https()
        => Assert.Equal(["https://filmy.pl", "http://filmy.pl"], ServerAddress.Candidates("filmy.pl"));

    [Fact]
    public void Podany_protokół_jest_szanowany() => Assert.Equal(["http://filmy.pl"], ServerAddress.Candidates("http://filmy.pl"));

    [Theory]
    [InlineData(92, "1 h 32 min")]
    [InlineData(48, "48 min")]
    public void Czas_trwania(int minutes, string expected) => Assert.Equal(expected, Format.Duration(minutes * 60L * Format.TicksPerSecond));

    [Theory]
    [InlineData(3725, "1:02:05")]
    [InlineData(65, "1:05")]
    [InlineData(-3, "0:00")]
    public void Czas_odtwarzania(long seconds, string expected) => Assert.Equal(expected, Format.Time(seconds));

    static Item WithStreams(params MediaStream[] streams) => new() { Id = "x", MediaSources = [new() { Id = "s", MediaStreams = [.. streams] }] };

    [Fact]
    public void Plakietki_jakości_wynikają_z_pliku()
        => Assert.Equal(["4K UHD", "HDR10+", "Dolby Atmos"], WithStreams(
            new() { Type = "Video", Width = 3840, VideoRangeType = "HDR10Plus" }, new() { Type = "Audio", DisplayTitle = "English - Dolby Atmos" }).Badges());

    [Fact]
    public void Zwykły_plik_nie_ma_plakietki_hdr()
        => Assert.Equal(["Full HD"], WithStreams(new MediaStream { Type = "Video", Width = 1920, VideoRangeType = "SDR" }).Badges());

    [Fact]
    public void Nowość_trwa_dwa_tygodnie_i_znika_po_obejrzeniu()
    {
        var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
        Item Added(int days, bool played = false) => new() { Id = "x", DateCreated = now.AddDays(-days), UserData = new() { Played = played } };
        Assert.True(Added(13).IsNew(now));
        Assert.False(Added(15).IsNew(now));
        Assert.False(Added(1, played: true).IsNew(now));
    }

    [Theory]
    [InlineData("PL-7", "7+")]
    [InlineData("PG-13", "PG-13")]
    [InlineData(" ", null)]
    public void Oznaczenie_wieku(string rating, string? expected) => Assert.Equal(expected, Format.Age(rating));

    [Fact]
    public void Pin_pasuje_tylko_właściwy()
    {
        var profile = new Profile("http://s", "u", "Jan", "t").WithPin("1234");
        Assert.True(profile.PinMatches("1234"));
        Assert.False(profile.PinMatches("4321"));
        Assert.True(profile.WithPin(null).PinMatches("cokolwiek"));
        Assert.DoesNotContain("1234", profile.Pin!);
    }
}
