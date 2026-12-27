import Foundation

let ticksPerSecond: Double = 10_000_000

struct Profile: Codable, Equatable, Identifiable {
    var server: String
    var userId: String
    var userName: String
    var token: String
    var imageTag: String?
    var id: String { server + "|" + userId }
}

/// Nazwa pola tak, jak wysyła ją serwer.
struct JSONKey: CodingKey {
    let stringValue: String
    var intValue: Int? { nil }
    init(_ name: String) { stringValue = name }
    init?(stringValue: String) { self.stringValue = stringValue }
    init?(intValue: Int) { nil }
}

extension KeyedDecodingContainer where K == JSONKey {
    /// Brak pola, null albo nieznany typ dają nil: jedna dziwna wartość nie może ukryć całej biblioteki.
    func value<T: Decodable>(_ name: String) -> T? { (try? decodeIfPresent(T.self, forKey: JSONKey(name))) ?? nil }
}

struct User: Decodable, Identifiable {
    let id: String
    let name: String
    let imageTag: String?
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: JSONKey.self)
        id = try c.decode(String.self, forKey: JSONKey("Id"))
        name = c.value("Name") ?? ""
        imageTag = c.value("PrimaryImageTag")
    }
}

struct AuthResult: Decodable {
    let token: String
    let user: User
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: JSONKey.self)
        token = try c.decode(String.self, forKey: JSONKey("AccessToken"))
        user = try c.decode(User.self, forKey: JSONKey("User"))
    }
}

struct ServerInfo: Decodable {
    let id: String
    init(from decoder: Decoder) throws {
        id = try decoder.container(keyedBy: JSONKey.self).decode(String.self, forKey: JSONKey("Id"))
    }
}

struct QuickConnect: Decodable {
    let secret: String
    let code: String
    let authenticated: Bool
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: JSONKey.self)
        secret = c.value("Secret") ?? ""
        code = c.value("Code") ?? ""
        authenticated = c.value("Authenticated") ?? false
    }
}

struct UserData: Decodable, Hashable {
    let positionTicks: Double
    let played: Bool
    let favorite: Bool
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: JSONKey.self)
        positionTicks = c.value("PlaybackPositionTicks") ?? 0
        played = c.value("Played") ?? false
        favorite = c.value("IsFavorite") ?? false
    }
}

struct MediaStream: Decodable, Hashable {
    let type: String
    let isExternal: Bool
    let index: Int
    let path: String?
    let codec: String?
    let language: String?
    let title: String?
    let width: Int?
    let range: String?
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: JSONKey.self)
        type = c.value("Type") ?? ""
        isExternal = c.value("IsExternal") ?? false
        index = c.value("Index") ?? 0
        path = c.value("Path")
        codec = c.value("Codec")
        language = c.value("Language")
        title = c.value("DisplayTitle")
        width = c.value("Width")
        range = c.value("VideoRangeType")
    }

    /// Numery ścieżek mogą się przesunąć po dołożeniu pliku, więc ich nie porównujemy.
    fileprivate var identity: [String?] { [type, String(isExternal), path, codec, language, title] }
}

struct MediaSource: Decodable, Hashable {
    let id: String
    let streams: [MediaStream]
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: JSONKey.self)
        id = try c.decode(String.self, forKey: JSONKey("Id"))
        streams = c.value("MediaStreams") ?? []
    }
}

struct Person: Decodable, Hashable {
    let id: String
    let name: String
    let role: String?
    let imageTag: String?
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: JSONKey.self)
        id = c.value("Id") ?? ""
        name = c.value("Name") ?? ""
        role = c.value("Role")
        imageTag = c.value("PrimaryImageTag")
    }
}

struct RemoteTrailer: Decodable, Hashable {
    let url: String
    init(from decoder: Decoder) throws { url = try decoder.container(keyedBy: JSONKey.self).value("Url") ?? "" }
}

/// Napisy znalezione przez serwer (wtyczkę, np. OpenSubtitles), jeszcze niepobrane.
struct RemoteSubtitle: Decodable, Identifiable, Equatable {
    let id: String
    let name: String
    let downloads: Int?
    let matchesFile: Bool
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: JSONKey.self)
        id = try c.decode(String.self, forKey: JSONKey("Id"))
        name = c.value("Name") ?? ""
        downloads = c.value("DownloadCount")
        matchesFile = c.value("IsHashMatch") ?? false
    }
}

struct Item: Decodable, Identifiable, Hashable {
    let id: String
    let name: String
    let type: String
    let collectionType: String?
    let overview: String?
    let year: Int?
    let runTimeTicks: Double?
    let seriesId: String?
    let seasonId: String?
    let seriesName: String?
    let season: Int?
    let episode: Int?
    let imageTags: [String: String]
    let backdropTags: [String]
    let parentLogoItemId: String?
    let parentBackdropItemId: String?
    let userData: UserData?
    let genres: [String]
    let rating: Double?
    let officialRating: String?
    let people: [Person]
    let trailers: [RemoteTrailer]
    let mediaSources: [MediaSource]

    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: JSONKey.self)
        id = try c.decode(String.self, forKey: JSONKey("Id"))
        name = c.value("Name") ?? ""
        type = c.value("Type") ?? ""
        collectionType = c.value("CollectionType")
        overview = c.value("Overview")
        year = c.value("ProductionYear")
        runTimeTicks = c.value("RunTimeTicks")
        seriesId = c.value("SeriesId")
        seasonId = c.value("SeasonId")
        seriesName = c.value("SeriesName")
        season = c.value("ParentIndexNumber")
        episode = c.value("IndexNumber")
        imageTags = c.value("ImageTags") ?? [:]
        backdropTags = c.value("BackdropImageTags") ?? []
        parentLogoItemId = c.value("ParentLogoItemId")
        parentBackdropItemId = c.value("ParentBackdropItemId")
        userData = c.value("UserData")
        genres = c.value("Genres") ?? []
        rating = c.value("CommunityRating")
        officialRating = c.value("OfficialRating")
        people = c.value("People") ?? []
        trailers = c.value("RemoteTrailers") ?? []
        mediaSources = c.value("MediaSources") ?? []
    }

    var resumeTicks: Double { userData?.positionTicks ?? 0 }
    var isPlayable: Bool { ["Movie", "Episode", "Video"].contains(type) }
    var isFolder: Bool { ["BoxSet", "Folder", "CollectionFolder"].contains(type) }
    var isVideoLibrary: Bool { [nil, "movies", "tvshows", "boxsets", "homevideos", "mixed"].contains(collectionType) }

    /// Ułamek obejrzenia albo nil, gdy nie ma czego pokazać.
    var watched: Double? {
        guard let run = runTimeTicks, run > 0, resumeTicks > 0 else { return nil }
        return min(max(resumeTicks / run, 0.01), 0.99)
    }

    func label(letter: String) -> String {
        guard type == "Episode" else { return name }
        return "\(seriesName ?? "") · S\(season ?? 0):\(letter)\(episode ?? 0) \(name)"
    }

    /// Plakietki jakości liczone z prawdziwych strumieni pliku.
    var badges: [String] {
        let streams = mediaSources.first?.streams ?? []
        let video = streams.first { $0.type == "Video" }
        var all: [String] = []
        switch video?.width ?? 0 {
        case 3200...: all.append("4K UHD")
        case 1800...: all.append("Full HD")
        case 1200...: all.append("HD")
        default: break
        }
        if let range = video?.range, range != "SDR", range != "Unknown" {
            all.append(range.hasPrefix("DOVI") ? "Dolby Vision" : range.replacingOccurrences(of: "Plus", with: "+"))
        }
        if streams.contains(where: { $0.type == "Audio" && ($0.title ?? "").localizedCaseInsensitiveContains("Atmos") }) { all.append("Dolby Atmos") }
        return all
    }
}

struct ItemList: Decodable {
    let items: [Item]
    let total: Int
    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: JSONKey.self)
        items = try c.decodeIfPresent([Item].self, forKey: JSONKey("Items")) ?? []
        total = c.value("TotalRecordCount") ?? 0
    }
}

enum Sort: String, CaseIterable, Hashable {
    case name, added, year, rating
    var by: String { ["name": "SortName", "added": "DateCreated", "year": "PremiereDate,SortName", "rating": "CommunityRating,SortName"][rawValue]! }
    var order: String { self == .name ? "Ascending" : "Descending" }
}

enum Filter: String, CaseIterable, Hashable {
    case all, unwatched, started, favorites
    var api: String? { ["unwatched": "IsUnplayed", "started": "IsResumable", "favorites": "IsFavorite"][rawValue] }
}

/// Ścieżka, której wcześniej nie było.
func newSubtitle(before: [MediaStream], after: [MediaStream]) -> MediaStream? {
    var known = before.map(\.identity)
    return after.first { stream in
        guard let i = known.firstIndex(of: stream.identity) else { return true }
        known.remove(at: i)
        return false
    }
}

extension Array where Element == Item {
    /// Następny odcinek w sezonie albo nil po ostatnim.
    func following(_ id: String) -> Item? {
        guard let i = firstIndex(where: { $0.id == id }), i + 1 < count else { return nil }
        return self[i + 1]
    }
}

/// "1 h 32 min" albo "48 min".
func formatDuration(_ ticks: Double) -> String {
    let minutes = Int(ticks / ticksPerSecond / 60)
    return minutes >= 60 ? "\(minutes / 60) h \(minutes % 60) min" : "\(minutes) min"
}

func formatTime(_ seconds: Double) -> String {
    let s = seconds.isFinite ? Int(Swift.max(0, seconds)) : 0
    return s >= 3600 ? String(format: "%d:%02d:%02d", s / 3600, s / 60 % 60, s % 60) : String(format: "%d:%02d", s / 60, s % 60)
}

/// "PL-7" albo "7" -> "7+"; inne oznaczenia (np. PG-13) bez zmian.
func ageLabel(_ rating: String?) -> String? {
    guard let value = rating?.trimmingCharacters(in: .whitespaces), !value.isEmpty else { return nil }
    let number = value.replacingOccurrences(of: "PL-", with: "").replacingOccurrences(of: "+", with: "")
    return Int(number) != nil ? number + "+" : value
}
