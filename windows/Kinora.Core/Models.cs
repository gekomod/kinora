using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Kinora.Core;

/// <param name="Pin">Skrót PIN-u; null = profil bez blokady.</param>
public record Profile(string Server, string UserId, string UserName, string Token, string? ImageTag = null, string? Pin = null)
{
    [JsonIgnore] public string Key => Server + "|" + UserId;

    // PIN to blokada przed dziećmi, a nie szyfrowanie; tokeny osobno chroni Windows.
    string Hash(string pin) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{UserId}:{pin}")));
    public Profile WithPin(string? pin) => this with { Pin = pin == null ? null : Hash(pin) };
    public bool PinMatches(string entered) => Pin == null || Pin == Hash(entered);
}

public class AuthResult { public string AccessToken { get; set; } = ""; public User User { get; set; } = new(); }
public class User { public string Id { get; set; } = ""; public string Name { get; set; } = ""; public string? PrimaryImageTag { get; set; } public UserPolicy? Policy { get; set; } }
public class UserPolicy { public bool EnableContentDownloading { get; set; } }
public class ServerInfo { public string Id { get; set; } = ""; public string Version { get; set; } = ""; public string ServerName { get; set; } = ""; }
public class QuickConnect { public string Secret { get; set; } = ""; public string Code { get; set; } = ""; public bool Authenticated { get; set; } }
public class RemoteTrailer { public string? Url { get; set; } }
public class TvProgram { public string? Name { get; set; } }

public class ItemList
{
    public List<Item> Items { get; set => field = value ?? []; } = [];
    public int TotalRecordCount { get; set; }
}

public class Person
{
    public string Id { get; set; } = "";
    public string Name { get; set => field = value ?? ""; } = "";
    public string? Role { get; set; }
    public string? PrimaryImageTag { get; set; }
}

public class UserData
{
    public long PlaybackPositionTicks { get; set; }
    public bool Played { get; set; }
    public bool IsFavorite { get; set; }
    public DateTimeOffset? LastPlayedDate { get; set; }
}

public class MediaSource
{
    public string Id { get; set => field = value ?? ""; } = "";
    public string? Container { get; set; }
    public long? Size { get; set; }
    public string? LiveStreamId { get; set; }
    public bool SupportsDirectPlay { get; set; }
    public bool SupportsDirectStream { get; set; }
    public List<MediaStream> MediaStreams { get; set => field = value ?? []; } = [];
}

/// <summary>Napisy znalezione przez serwer (wtyczkę, np. OpenSubtitles), jeszcze niepobrane.</summary>
public class RemoteSubtitle
{
    public string Id { get; set => field = value ?? ""; } = "";
    public string Name { get; set => field = value ?? ""; } = "";
    public int? DownloadCount { get; set; }
    public bool? IsHashMatch { get; set; }
}

public class MediaStream
{
    public string? Path { get; set; }
    public string Type { get; set; } = "";
    public bool IsExternal { get; set; }
    public int Index { get; set; }
    public string? Codec { get; set; }
    public string? Language { get; set; }
    public string? DisplayTitle { get; set; }
    public int? Width { get; set; }
    public string? VideoRangeType { get; set; }

    [JsonIgnore] public string SubtitleExtension => Codec?.ToLowerInvariant() switch { "ass" or "ssa" => "ass", "vtt" or "webvtt" => "vtt", _ => "srt" };
}

public class Item
{
    public string Id { get; set; } = "";
    public string Name { get; set => field = value ?? ""; } = "";
    public string Type { get; set => field = value ?? ""; } = "";
    public string? CollectionType { get; set; }
    public string? Overview { get; set; }
    public int? ProductionYear { get; set; }
    public long? RunTimeTicks { get; set; }
    public string? SeriesId { get; set; }
    public string? SeasonId { get; set; }
    public string? SeriesName { get; set; }
    public int? ParentIndexNumber { get; set; }
    public int? IndexNumber { get; set; }
    public Dictionary<string, string> ImageTags { get; set => field = value ?? []; } = [];
    public List<string> BackdropImageTags { get; set => field = value ?? []; } = [];
    public string? ParentLogoItemId { get; set; }
    public string? ParentBackdropItemId { get; set; }
    public UserData UserData { get; set => field = value ?? new(); } = new();
    public List<string> Genres { get; set => field = value ?? []; } = [];
    public double? CommunityRating { get; set; }
    public string? OfficialRating { get; set; }
    public List<string> ProductionLocations { get; set => field = value ?? []; } = [];
    public List<Person> People { get; set => field = value ?? []; } = [];
    public string? OriginalTitle { get; set; }
    public List<RemoteTrailer> RemoteTrailers { get; set => field = value ?? []; } = [];
    public DateTimeOffset? DateCreated { get; set; }
    public DateTimeOffset? DateLastMediaAdded { get; set; }
    public List<MediaSource> MediaSources { get; set => field = value ?? []; } = [];
    public string? ChannelNumber { get; set; }
    public TvProgram? CurrentProgram { get; set; }

    [JsonIgnore] public bool IsPlayable => Type is "Movie" or "Episode" or "Video";
    [JsonIgnore] public bool IsFolder => Type is "BoxSet" or "Folder" or "CollectionFolder";
    [JsonIgnore] public bool IsVideoLibrary => CollectionType is null or "movies" or "tvshows" or "boxsets" or "homevideos" or "mixed";
    [JsonIgnore] public string Label => Type == "Episode" ? $"{SeriesName} · S{ParentIndexNumber ?? 0}:O{IndexNumber ?? 0} {Name}" : Name;
    [JsonIgnore] public DateTimeOffset? Added => DateLastMediaAdded ?? DateCreated;

    /// <summary>Plakietki jakości liczone z prawdziwych strumieni pliku.</summary>
    public List<string> Badges()
    {
        var streams = MediaSources.FirstOrDefault()?.MediaStreams ?? [];
        var video = streams.FirstOrDefault(s => s.Type == "Video");
        var list = new List<string>();
        if (video?.Width >= 3200) list.Add("4K UHD");
        else if (video?.Width >= 1800) list.Add("Full HD");
        else if (video?.Width >= 1200) list.Add("HD");
        if (video?.VideoRangeType is { Length: > 0 } range && range is not ("SDR" or "Unknown"))
            list.Add(range.StartsWith("DOVI") ? "Dolby Vision" : range.Replace("Plus", "+"));
        if (streams.Any(s => s.Type == "Audio" && s.DisplayTitle?.Contains("Atmos", StringComparison.OrdinalIgnoreCase) == true)) list.Add("Dolby Atmos");
        return list;
    }

    /// <summary>Dodane w ostatnich dwóch tygodniach i jeszcze nieruszone.</summary>
    public bool IsNew(DateTimeOffset now) =>
        !UserData.Played && UserData.PlaybackPositionTicks <= 0 && Added is { } added && (now - added).TotalDays < 14;

    public int? WatchedPercent() => RunTimeTicks is > 0 and var run && UserData.PlaybackPositionTicks > 0
        ? (int)Math.Clamp(UserData.PlaybackPositionTicks * 100 / run, 1, 99) : null;
}

public static class Format
{
    public const long TicksPerSecond = 10_000_000;

    public static string Duration(long ticks)
    {
        var minutes = ticks / TicksPerSecond / 60;
        return minutes >= 60 ? $"{minutes / 60} h {minutes % 60} min" : $"{minutes} min";
    }

    public static string Time(long seconds)
    {
        var s = Math.Max(0, seconds);
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }

    /// <summary>"PL-7" albo "7" -> "7+"; inne oznaczenia bez zmian.</summary>
    public static string? Age(string? rating)
    {
        var value = rating?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        var number = (value.StartsWith("PL-") ? value[3..] : value).TrimEnd('+');
        return int.TryParse(number, out _) ? number + "+" : value;
    }
}
