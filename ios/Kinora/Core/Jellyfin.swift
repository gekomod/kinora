import Foundation

struct HttpError: Error, Equatable { let code: Int }
struct BadAddress: Error {}

struct Device { let name: String; let id: String; let version: String }

/// "dom.local:8096/jellyfin/" -> "http://dom.local:8096/jellyfin"; nil, gdy to nie jest adres.
func normalizeServer(_ input: String) -> String? {
    var text = input.trimmingCharacters(in: .whitespacesAndNewlines)
    guard !text.isEmpty, !text.contains(" ") else { return nil }
    if !text.contains("://") { text = "http://" + text }
    while text.hasSuffix("/") { text.removeLast() }
    guard let parts = URLComponents(string: text), let host = parts.host, !host.isEmpty,
          ["http", "https"].contains(parts.scheme?.lowercased() ?? "") else { return nil }
    return text
}

func isLocal(_ host: String) -> Bool {
    if !host.contains(".") || [".local", ".lan", ".home"].contains(where: host.hasSuffix) { return true }
    return host.range(of: #"^(10\.|127\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.|100\.(6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.)"#, options: .regularExpression) != nil
}

/// Adresy do sprawdzenia, gdy użytkownik nie podał http:// ani https://.
func serverCandidates(_ input: String) -> [String] {
    guard let normalized = normalizeServer(input), let parts = URLComponents(string: normalized), let host = parts.host else { return [] }
    if input.contains("://") { return [normalized] }
    let text = String(normalized.dropFirst("http://".count))
    let local = isLocal(host)
    let plain = (local ? ["http", "https"] : ["https", "http"]).map { "\($0)://\(text)" }
    // W sieci lokalnej bez portu próbujemy najpierw domyślnych portów Jellyfin i Kinora-Server.
    let ports = parts.port == nil && local && !text.contains("/") ? ["http://\(text):8096", "http://\(text):8787", "https://\(text):8920"] : []
    return ports + plain
}

/// Pierwszy adres, pod którym odpowiada serwer, albo nil.
func findServer(_ input: String, device: Device) async throws -> String? {
    for address in serverCandidates(input) {
        try Task.checkCancellation()
        if (try? await Jellyfin(server: address, device: device).info()) != nil { return address }
    }
    try Task.checkCancellation()
    return nil
}

final class Jellyfin {
    enum Report: String { case start = "Sessions/Playing", progress = "Sessions/Playing/Progress", stop = "Sessions/Playing/Stopped" }

    let server: String
    let token: String?
    let userId: String
    private let device: Device
    private let http: URLSession

    static let session: URLSession = {
        let c = URLSessionConfiguration.default
        c.timeoutIntervalForRequest = 15
        c.requestCachePolicy = .reloadIgnoringLocalCacheData
        c.httpCookieStorage = nil
        return URLSession(configuration: c)
    }()

    init(server: String, device: Device, token: String? = nil, userId: String = "", http: URLSession = Jellyfin.session) {
        self.server = server
        self.device = device
        self.token = token
        self.userId = userId
        self.http = http
    }

    func url(_ path: String, _ query: [(String, Any?)] = []) throws -> URL {
        guard var parts = URLComponents(string: server + "/" + path) else { throw BadAddress() }
        let items = query.compactMap { name, value in value.map { URLQueryItem(name: name, value: "\($0)") } }
        if !items.isEmpty {
            parts.queryItems = items
            // URLComponents zostawia "+", a serwer czyta go jako spację.
            parts.percentEncodedQuery = parts.percentEncodedQuery?.replacingOccurrences(of: "+", with: "%2B")
        }
        guard let url = parts.url else { throw BadAddress() }
        return url
    }

    var authorization: String {
        // Nagłówki HTTP przyjmują tylko ASCII.
        func clean(_ s: String) -> String { String(s.unicodeScalars.filter { (32...126).contains($0.value) && $0 != "\"" && $0 != "," }.map(Character.init)) }
        let base = "MediaBrowser Client=\"Kinora\", Device=\"\(clean(device.name))\", DeviceId=\"\(clean(device.id))\", Version=\"\(clean(device.version))\""
        return token.map { "\(base), Token=\"\($0)\"" } ?? base
    }

    /// Sam token, bez przecinków: mpv traktuje przecinek jako separator nagłówków.
    var playerAuthorization: String { "MediaBrowser Token=\"\(token ?? "")\"" }

    @discardableResult
    private func call(_ url: URL, method: String = "GET", body: [String: Any]? = nil) async throws -> Data {
        var request = URLRequest(url: url)
        request.httpMethod = method
        request.setValue(authorization, forHTTPHeaderField: "Authorization")
        if let body {
            request.setValue("application/json", forHTTPHeaderField: "Content-Type")
            request.httpBody = try JSONSerialization.data(withJSONObject: body)
        }
        let (data, response) = try await http.data(for: request)
        let code = (response as? HTTPURLResponse)?.statusCode ?? 0
        guard (200..<300).contains(code) else { throw HttpError(code: code) }
        return data
    }

    private func get<T: Decodable>(_ path: String, _ query: [(String, Any?)] = []) async throws -> T {
        try JSONDecoder().decode(T.self, from: await call(url(path, query)))
    }

    private func list(_ path: String, _ query: [(String, Any?)]) async throws -> [Item] {
        let result: ItemList = try await get(path, [("userId", userId)] + query)
        return result.items
    }

    // MARK: logowanie

    func info() async throws -> ServerInfo { try await get("System/Info/Public") }

    private func profile(_ data: Data) throws -> Profile {
        let r = try JSONDecoder().decode(AuthResult.self, from: data)
        return Profile(server: server, userId: r.user.id, userName: r.user.name, token: r.token, imageTag: r.user.imageTag)
    }

    func login(_ name: String, _ password: String) async throws -> Profile {
        try profile(await call(url("Users/AuthenticateByName"), method: "POST", body: ["Username": name, "Pw": password]))
    }

    func quickStart() async throws -> QuickConnect {
        try JSONDecoder().decode(QuickConnect.self, from: await call(url("QuickConnect/Initiate"), method: "POST", body: [:]))
    }

    /// Profil, gdy kod został zatwierdzony na innym urządzeniu.
    func quickPoll(_ secret: String) async throws -> Profile? {
        let state: QuickConnect = try await get("QuickConnect/Connect", [("secret", secret)])
        guard state.authenticated else { return nil }
        return try profile(await call(url("Users/AuthenticateWithQuickConnect"), method: "POST", body: ["Secret": secret]))
    }

    // MARK: biblioteka

    func views() async throws -> [Item] { try await list("UserViews", []) }
    func resume() async throws -> [Item] { try await list("UserItems/Resume", [("mediaTypes", "Video"), ("limit", 20)]) }
    func nextUp() async throws -> [Item] { try await list("Shows/NextUp", [("limit", 20)]) }
    func latest(_ parent: String?) async throws -> [Item] { try await get("Items/Latest", [("userId", userId), ("parentId", parent), ("limit", 20)]) }
    func item(_ id: String) async throws -> Item { try await get("Items/\(id)", [("userId", userId)]) }
    func similar(_ id: String) async throws -> [Item] { try await list("Items/\(id)/Similar", [("limit", 12)]) }
    func seasons(_ series: String) async throws -> [Item] { try await list("Shows/\(series)/Seasons", []) }

    func episodes(_ series: String, season: String) async throws -> [Item] {
        try await list("Shows/\(series)/Episodes", [("seasonId", season), ("fields", "Overview,MediaSources")])
    }

    /// Odcinek, od którego należy kontynuować serial.
    func nextEpisode(_ series: String) async throws -> Item? {
        try await list("Shows/NextUp", [("seriesId", series), ("enableResumable", true), ("limit", 1)]).first
    }

    /// Pozycje na baner: losowe filmy i seriale, które mają tło.
    func featured() async throws -> [Item] {
        try await list("Items", [("recursive", true), ("includeItemTypes", "Movie,Series"), ("sortBy", "Random"), ("imageTypes", "Backdrop"),
                                 ("fields", "Overview,Genres"), ("limit", 6)])
    }

    func favorites() async throws -> [Item] {
        try await list("Items", [("recursive", true), ("filters", "IsFavorite"), ("includeItemTypes", "Movie,Series,Episode")])
    }

    func search(_ term: String) async throws -> [Item] {
        try await list("Items", [("searchTerm", term), ("recursive", true), ("includeItemTypes", "Movie,Series,Episode"), ("limit", 60)])
    }

    func browse(parent: String?, collection: String?, start: Int, sort: Sort, filter: Filter) async throws -> ItemList {
        // W bibliotekach filmów i seriali szukamy też w podfolderach; w folderach i kolekcjach pokazujemy zawartość.
        let type: String?
        switch collection {
        case "movies": type = "Movie"
        case "tvshows": type = "Series"
        default: type = parent == nil ? "Movie,Series" : nil
        }
        return try await get("Items", [
            ("userId", userId), ("parentId", parent), ("sortBy", sort.by), ("sortOrder", sort.order), ("recursive", type == nil ? nil : true),
            ("includeItemTypes", type), ("filters", filter.api), ("startIndex", start), ("limit", 60),
        ])
    }

    func setFavorite(_ id: String, _ on: Bool) async throws {
        try await call(url("UserFavoriteItems/\(id)", [("userId", userId)]), method: on ? "POST" : "DELETE")
    }

    func setPlayed(_ id: String, _ on: Bool) async throws {
        try await call(url("UserPlayedItems/\(id)", [("userId", userId)]), method: on ? "POST" : "DELETE")
    }

    // MARK: odtwarzanie

    /// Zawsze oryginalny plik: static=true wyłącza przetwarzanie po stronie serwera.
    func streamUrl(_ id: String, source: String) throws -> URL { try url("Videos/\(id)/stream", [("static", true), ("mediaSourceId", source)]) }

    /// Napisy trzymane obok pliku trzeba dołączyć osobno.
    func subtitleUrl(_ id: String, source: String, _ stream: MediaStream) throws -> URL {
        let ext: String
        switch stream.codec?.lowercased() {
        case "ass", "ssa": ext = "ass"
        case "vtt", "webvtt": ext = "vtt"
        default: ext = "srt"
        }
        return try url("Videos/\(id)/\(source)/Subtitles/\(stream.index)/Stream.\(ext)")
    }

    func report(_ kind: Report, _ id: String, source: String, seconds: Double, paused: Bool) async throws {
        try await call(url(kind.rawValue), method: "POST", body: [
            "ItemId": id, "MediaSourceId": source, "PositionTicks": Int64(max(0, seconds) * ticksPerSecond),
            "IsPaused": paused, "PlayMethod": "DirectPlay", "CanSeek": true,
        ])
    }

    /// Szuka napisów przez wtyczkę serwera. Najpierw pasujące do pliku, potem popularne.
    func findSubtitles(_ id: String, language: String) async throws -> [RemoteSubtitle] {
        let code = ["pl": "pol", "de": "ger"][language] ?? "eng"
        let found: [RemoteSubtitle] = try await get("Items/\(id)/RemoteSearch/Subtitles/\(code)")
        return found.enumerated().sorted { a, b in
            if a.element.matchesFile != b.element.matchesFile { return a.element.matchesFile }
            let x = a.element.downloads ?? 0, y = b.element.downloads ?? 0
            return x == y ? a.offset < b.offset : x > y
        }.map(\.element)
    }

    /// Serwer pobiera napisy w tle i nie mówi o niepowodzeniu, więc czekamy na nową ścieżkę; nil, gdy się nie pojawiła.
    func addSubtitle(_ id: String, source: String, subtitle: String, tries: Int = 20, pause: Double = 1.5) async throws -> MediaStream? {
        func external() async throws -> [MediaStream] {
            let all = try await item(id).mediaSources
            return (all.first { $0.id == source } ?? all.first)?.streams.filter { $0.type == "Subtitle" && $0.isExternal } ?? []
        }
        let before = try await external()
        var allowed = CharacterSet.alphanumerics
        allowed.insert(charactersIn: "-._~")
        guard let name = subtitle.addingPercentEncoding(withAllowedCharacters: allowed) else { throw BadAddress() }
        try await call(url("Items/\(id)/RemoteSearch/Subtitles/\(name)"), method: "POST", body: [:])
        for _ in 0..<tries {
            if let new = newSubtitle(before: before, after: try await external()) { return new }
            try await Task.sleep(nanoseconds: UInt64(pause * 1_000_000_000))
        }
        return nil
    }

    // MARK: obrazki

    func image(_ id: String, _ kind: String, width: Int) -> URL? {
        try? url("Items/\(id)/Images/\(kind)", [("fillWidth", kind == "Logo" ? nil : width), ("maxWidth", width)])
    }
    func poster(_ i: Item) -> URL? {
        i.imageTags["Primary"] != nil ? image(i.id, "Primary", width: 400) : i.seriesId.flatMap { image($0, "Primary", width: 400) }
    }
    func backdrop(_ i: Item) -> URL? {
        !i.backdropTags.isEmpty ? image(i.id, "Backdrop", width: 1280) : i.parentBackdropItemId.flatMap { image($0, "Backdrop", width: 1280) }
    }
    func logo(_ i: Item) -> URL? {
        i.imageTags["Logo"] != nil ? image(i.id, "Logo", width: 600) : i.parentLogoItemId.flatMap { image($0, "Logo", width: 600) }
    }
    func avatar(_ p: Profile) -> URL? { p.imageTag.flatMap { try? url("UserImage", [("userId", p.userId), ("tag", $0)]) } }
}
