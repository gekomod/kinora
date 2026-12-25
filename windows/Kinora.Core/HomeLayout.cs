namespace Kinora.Core;

/// <summary>Sekcje strony głównej wybrane przez profil, w jego kolejności.</summary>
public static class HomeLayout
{
    /// <summary>Baner sięga pod pasek okna, więc zawsze jest pierwszy.</summary>
    public const string Hero = "hero";
    public static readonly string[] All = [Hero, "tiles", "resume", "latest", "nextup", "foryou", "random", "mylist"];
    public static readonly string[] Default = [Hero, "tiles", "resume", "latest"];

    /// <summary>Zapisany wybór bez nieznanych i powtórzonych sekcji; bez zapisu domyślny.</summary>
    public static List<string> Clean(IEnumerable<string>? saved) => [.. (saved ?? Default).Where(All.Contains).Distinct().OrderBy(s => s != Hero)];

    /// <summary>Włączona sekcja trafia na koniec, wyłączona znika.</summary>
    public static List<string> Toggle(List<string> shown, string id) => Clean(shown.Contains(id) ? shown.Where(s => s != id) : shown.Append(id));

    public static bool CanMove(List<string> shown, string id, int step)
    {
        int from = shown.IndexOf(id), to = from + step;
        return from >= 0 && id != Hero && to >= 0 && to < shown.Count && shown[to] != Hero;
    }

    public static List<string> Move(List<string> shown, string id, int step)
    {
        if (!CanMove(shown, id, step)) return shown;
        var list = shown.ToList();
        var from = list.IndexOf(id);
        (list[from], list[from + step]) = (list[from + step], list[from]);
        return list;
    }
}
