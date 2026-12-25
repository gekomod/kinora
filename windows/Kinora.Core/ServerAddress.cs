using System.Text.RegularExpressions;

namespace Kinora.Core;

public static partial class ServerAddress
{
    [GeneratedRegex(@"^(10\.|127\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.|100\.(6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.)")]
    private static partial Regex PrivateIp();

    /// <summary>"dom.local:8096/jellyfin/" -> "http://dom.local:8096/jellyfin"; null, gdy to nie jest adres.</summary>
    public static string? Normalize(string input)
    {
        var text = input.Trim();
        if (text == "") return null;
        if (!text.Contains("://")) text = "http://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.Host == "") return null;
        return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }

    static bool IsLocal(string host) =>
        !host.Contains('.') || host.EndsWith(".local") || host.EndsWith(".lan") || host.EndsWith(".home") || PrivateIp().IsMatch(host);

    /// <summary>Adresy do sprawdzenia, gdy użytkownik nie podał http:// ani https://.</summary>
    public static IReadOnlyList<string> Candidates(string input)
    {
        var text = input.Trim().TrimEnd('/');
        if (Normalize(text) is not { } normalized) return [];
        if (text.Contains("://")) return [normalized];
        var local = IsLocal(new Uri(normalized).Host);
        var hasPort = Regex.IsMatch(text.Split('/')[0], @":\d+$");
        var list = new List<string>();
        // W sieci lokalnej bez portu próbujemy też domyślnych portów Jellyfin.
        if (!hasPort && local && !text.Contains('/')) list.AddRange([$"http://{text}:8096", $"https://{text}:8920"]);
        list.AddRange(local ? [$"http://{text}", $"https://{text}"] : [$"https://{text}", $"http://{text}"]);
        return [.. list.Select(Normalize).OfType<string>().Distinct()];
    }
}
