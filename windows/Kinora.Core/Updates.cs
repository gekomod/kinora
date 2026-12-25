using System.Security.Cryptography;
using System.Text.Json;

namespace Kinora.Core;

public record Update(int Build, string Version, string Url, string Sha256);

public static class Updates
{
    const string Latest = "https://api.github.com/repos/gekomod/kinora/releases/latest";
    const string Trusted = "https://github.com/gekomod/kinora/releases/download/";
    const string SetupName = "Kinora-Windows-Setup.exe";

    static async Task<HttpResponseMessage> Get(HttpClient http, string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("User-Agent", "Kinora-Windows");
        return (await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false)).EnsureSuccessStatusCode();
    }

    /// <summary>Nowsze wydanie dla Windows albo null. Numer rośnie tylko przy zmianach w windows/.</summary>
    public static async Task<Update?> Check(HttpClient http, int currentBuild)
    {
        using var response = await Get(http, Latest).ConfigureAwait(false);
        using var release = JsonDocument.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
        string? info = null, setup = null, digest = null;
        foreach (var asset in release.RootElement.GetProperty("assets").EnumerateArray())
        {
            var url = asset.GetProperty("browser_download_url").GetString()!;
            switch (asset.GetProperty("name").GetString())
            {
                case "windows.json": info = url; break;
                case SetupName:
                    setup = url;
                    digest = asset.TryGetProperty("digest", out var value) ? value.GetString() : null;
                    break;
            }
        }
        if (info?.StartsWith(Trusted) != true || setup?.StartsWith(Trusted) != true) return null;
        using var infoResponse = await Get(http, info).ConfigureAwait(false);
        using var json = JsonDocument.Parse(await infoResponse.Content.ReadAsStringAsync().ConfigureAwait(false));
        var build = json.RootElement.GetProperty("build").GetInt32();
        var sha = json.RootElement.GetProperty("sha256").GetString()!;
        if (digest != null && !digest.Equals("sha256:" + sha, StringComparison.OrdinalIgnoreCase)) return null;
        return build > currentBuild ? new Update(build, json.RootElement.GetProperty("version").GetString()!, setup, sha) : null;
    }

    public static async Task<string> Download(HttpClient http, Update update, string dir, IProgress<double>? progress)
    {
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, SetupName);
        using var response = await Get(http, update.Url).ConfigureAwait(false);
        var total = response.Content.Headers.ContentLength ?? 0;
        string hash;
        try
        {
            await using (var output = File.Create(file))
            await using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[256 * 1024];
                long done = 0;
                for (int n; (n = await input.ReadAsync(buffer).ConfigureAwait(false)) > 0;)
                {
                    sha.AppendData(buffer, 0, n);
                    await output.WriteAsync(buffer.AsMemory(0, n)).ConfigureAwait(false);
                    if (total > 0) progress?.Report((done += n) / (double)total);
                }
                hash = Convert.ToHexStringLower(sha.GetHashAndReset());
            }
            if (!hash.Equals(update.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Zła suma kontrolna instalatora");
        }
        catch { File.Delete(file); throw; }
        return file;
    }
}
