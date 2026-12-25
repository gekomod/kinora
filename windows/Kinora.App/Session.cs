using System.IO;
using System.Net.Http;
using Kinora.Core;

namespace Kinora.App;

/// <summary>Zalogowany profil i to, co wiadomo o jego serwerze.</summary>
class Session(Profile profile, JellyfinClient api)
{
    public Profile Profile { get; set; } = profile;
    public JellyfinClient Api => api;
    public List<Item> Views { get; private set; } = [];
    public bool HasLiveTv { get; private set; }
    public bool CanDownload { get; private set; }

    public async Task Refresh()
    {
        Views = await api.Views();
        // Brak zgody na te dwie rzeczy nie może zablokować reszty.
        try { HasLiveTv = (await api.Channels()).Count > 0; } catch (Exception e) when (IsNetwork(e)) { }
        try { CanDownload = await api.CanDownload(); } catch (Exception e) when (IsNetwork(e)) { }
    }

    public static bool IsNetwork(Exception e) => e is IOException or HttpRequestException or TaskCanceledException;

    public static string IconFor(Item view)
    {
        var n = view.Name.ToLowerInvariant();
        bool Any(params string[] words) => words.Any(n.Contains);
        return Any("anime") ? "torii" : Any("bajk", "dzieci", "kids", "cartoon", "animow", "animac") ? "bear" : Any("dokument", "documentar") ? "doc"
            : view.CollectionType switch { "movies" => "reel", "tvshows" => "tv", _ => "folder" };
    }
}
