using System.Text.Json.Serialization;

namespace Kinora.Core;

/// <summary>Ustawienia wspólne dla profili na tym komputerze.</summary>
public class AppSettings
{
    [JsonIgnore] public string Dir { get; private set; } = "";
    /// <summary>"" (jak język aplikacji), "pl", "en" albo "file" (jak w pliku).</summary>
    public string Audio { get; set; } = "";
    /// <summary>"", "pl", "en" albo "no" (wyłączone).</summary>
    public string Subtitles { get; set; } = "";
    /// <summary>"" (systemowy), "pl" albo "en".</summary>
    public string Language { get; set; } = "";
    public bool Autoplay { get; set; } = true;
    public bool Fill { get; set; }
    public bool CheckUpdates { get; set; } = true;
    /// <summary>Wygaszacz ekranu po 2 minutach bezczynności.</summary>
    public bool Screensaver { get; set; } = true;
    public double Volume { get; set; } = 100;
    public string DownloadDir { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "KINORA");
    /// <summary>Kolor aplikacji; nieznany oznacza fioletowy.</summary>
    public string Theme { get; set; } = "violet";
    /// <summary>Widoczne sekcje strony głównej w kolejności profilu.</summary>
    public Dictionary<string, List<string>> Home { get; set; } = [];
    /// <summary>Kiedy profil ostatnio otworzył dzwonek.</summary>
    public Dictionary<string, DateTimeOffset> BellSeen { get; set; } = [];

    public static AppSettings Load(string dir)
    {
        var s = JsonFile.Load(Path.Combine(dir, "settings.json"), () => new AppSettings());
        s.Dir = dir;
        return s;
    }

    public void Save() => JsonFile.Save(Path.Combine(Dir, "settings.json"), this);

    public Dictionary<string, string> PlayerOptions(string appLanguage)
    {
        static string? Codes(string v) => v switch { "pl" => "pol,pl", "en" => "eng,en", _ => null };
        var o = new Dictionary<string, string>();
        if (Codes(Audio == "" ? appLanguage : Audio) is { } a) o["alang"] = a;
        if (Codes(Subtitles) is { } s) o["slang"] = s;
        if (Subtitles == "no") o["sid"] = "no";
        if (Fill) o["panscan"] = "1.0";
        return o;
    }
}
