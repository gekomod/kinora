using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Kinora.Core;

/// <param name="File">Zwiastun z serwera.</param>
public record Trailer(string? File, string? YouTube);

/// <summary>
/// Zwiastun: plik na serwerze, link z metadanych, a na końcu zwykła strona wyszukiwania YouTube.
/// To ostatnie nie jest oficjalnym API i może przestać działać.
/// </summary>
public static partial class Trailers
{
    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")] private static partial Regex Id();
    [GeneratedRegex("""
        "videoRenderer":\{"videoId":"([A-Za-z0-9_-]{11})".*?"title":\{"runs":\[\{"text":"((?:[^"\\]|\\.)*)"
        """, RegexOptions.Singleline)] private static partial Regex Result();
    [GeneratedRegex(@"[^\p{L}\p{N}]+")] private static partial Regex Separator();
    static readonly ConcurrentDictionary<string, string> cache = new();

    public static string? VideoId(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        var host = Regex.Replace(uri.Host, @"^(www|m)\.", "");
        var id = host switch
        {
            "youtu.be" => uri.AbsolutePath.Trim('/'),
            "youtube.com" => Regex.Match(uri.Query, @"[?&]v=([^&]+)").Groups[1].Value,
            _ => "",
        };
        return Id().IsMatch(id) ? id : null;
    }

    static string[] Words(string? text) => Separator().Split((text ?? "").ToLowerInvariant()).Where(w => w != "").ToArray();

    /// <summary>Pierwszy wynik, który ma w nazwie cały tytuł i słowo „zwiastun” lub „trailer”.</summary>
    public static string? Pick(string page, IEnumerable<string?> titles)
    {
        var wanted = titles.Select(Words).Where(t => t.Length > 0).ToList();
        foreach (Match m in Result().Matches(page))
        {
            var found = Words(m.Groups[2].Value.Replace("\\u0026", " ")).ToHashSet();
            if ((found.Contains("zwiastun") || found.Contains("trailer")) && wanted.Any(t => t.All(found.Contains))) return m.Groups[1].Value;
        }
        return null;
    }

    public static async Task<Trailer?> Find(JellyfinClient api, Item item, string language)
    {
        try
        {
            if ((await api.LocalTrailers(item.Id)).FirstOrDefault() is { } local)
                return new(api.StreamUrl(local.Id, local.MediaSources.FirstOrDefault()?.Id ?? local.Id), null);
        }
        catch (Exception e) when (e is IOException or HttpRequestException or TaskCanceledException) { }
        if (item.RemoteTrailers.Select(t => VideoId(t.Url)).FirstOrDefault(id => id != null) is { } linked) return new(null, linked);
        if (item.Type is not ("Movie" or "Series")) return null;
        if (cache.TryGetValue(item.Id, out var known)) return new(null, known);
        try
        {
            var query = Uri.EscapeDataString($"{item.Name} {item.ProductionYear} {(language == "pl" ? "zwiastun" : "trailer")}");
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://www.youtube.com/results?search_query=" + query);
            request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/130 Safari/537.36");
            request.Headers.TryAddWithoutValidation("Accept-Language", language);
            // Odrzucenie opcjonalnych ciasteczek, inaczej w UE pojawia się strona zgody.
            request.Headers.TryAddWithoutValidation("Cookie", "SOCS=CAI");
            using var response = await JellyfinClient.DefaultHttp.SendAsync(request);
            if (!response.IsSuccessStatusCode || Pick(await response.Content.ReadAsStringAsync(), [item.Name, item.OriginalTitle]) is not { } id) return null;
            cache[item.Id] = id;
            return new(null, id);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return null; }
    }
}
