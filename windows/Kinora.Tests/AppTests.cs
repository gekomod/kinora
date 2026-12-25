using Kinora.App;

namespace Kinora.Tests;

public class AppTests
{
    [Fact]
    public void Każdy_tekst_ma_wersję_polską_i_angielską()
        => Assert.All(S.All, t => { Assert.NotEmpty(t.Value.Pl); Assert.NotEmpty(t.Value.En); Assert.Equal(t.Value.Pl.Contains("{0}"), t.Value.En.Contains("{0}")); });

    [Fact]
    public void Teksty_i_ikony_użyte_w_kodzie_istnieją()
    {
        var dir = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(dir, "Kinora.App"))) dir = Path.GetDirectoryName(dir)!;
        var code = string.Join("\n", Directory.GetFiles(Path.Combine(dir, "Kinora.App"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("obj")).Select(File.ReadAllText));
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(code, @"S\.T\(""(\w+)""")) Assert.True(S.All.ContainsKey(m.Groups[1].Value), m.Value);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(code, @"Icons\.Make\(""(\w+)""")) Assert.True(Icons.Has(m.Groups[1].Value), m.Value);
    }

    [Fact]
    public void Każdy_kolor_i_sekcja_mają_nazwę()
    {
        Assert.All(Palette.All, p => Assert.True(S.All.ContainsKey(p.Id), p.Id));
        Assert.All(HomeLayout.All, id => Assert.True(S.All.ContainsKey(id == "hero" ? "homehero" : id == "tiles" ? "hometiles" : id), id));
    }

    [Fact]
    public void Kolor_aplikacji_zmienia_odcień_ale_nie_jasność()
    {
        var violet = System.Windows.Media.Color.FromArgb(0x80, 0x8C, 0x2F, 0xF9);
        var yellow = System.Windows.Media.Color.FromRgb(0xF5, 0xD9, 0x0A);
        Assert.Equal(violet, Palette.Map(violet, Palette.All[0].Hue));
        foreach (var (id, hue) in Palette.All.Skip(1))
        {
            var c = Palette.Map(violet, hue);
            Assert.NotEqual(violet, c);
            Assert.Equal(violet.A, c.A);
            Assert.True(Math.Abs(Palette.Luminance(violet) - Palette.Luminance(c)) < .01, id);
            Assert.Equal(yellow, Palette.Map(yellow, hue));
        }
    }

    [Theory]
    [InlineData("Bajki", "movies", "bear")]
    [InlineData("Anime", "tvshows", "torii")]
    [InlineData("Filmy dokumentalne", "movies", "doc")]
    [InlineData("Filmy", "movies", "reel")]
    [InlineData("Seriale", "tvshows", "tv")]
    [InlineData("Wesela", "homevideos", "folder")]
    public void Ikona_biblioteki_wynika_z_nazwy_i_typu(string name, string type, string icon) => Assert.Equal(icon, Session.IconFor(new Item { Name = name, CollectionType = type }));
}
