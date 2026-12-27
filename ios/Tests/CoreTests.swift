import XCTest
@testable import Kinora

/// Odpowiada zamiast serwera i zapamiętuje pytania.
final class FakeServer: URLProtocol {
    static var answers: [(Int, String)] = []
    static var asked: [URLRequest] = []
    static var bodies: [String] = []
    override class func canInit(with request: URLRequest) -> Bool { true }
    override class func canonicalRequest(for request: URLRequest) -> URLRequest { request }
    override func startLoading() {
        Self.asked.append(request)
        var body = Data()
        if let stream = request.httpBodyStream {
            stream.open()
            var buffer = [UInt8](repeating: 0, count: 4096)
            while case let n = stream.read(&buffer, maxLength: buffer.count), n > 0 { body.append(contentsOf: buffer[..<n]) }
        }
        Self.bodies.append(String(decoding: body, as: UTF8.self))
        let (code, text) = Self.answers.count > 1 ? Self.answers.removeFirst() : Self.answers[0]
        client?.urlProtocol(self, didReceive: HTTPURLResponse(url: request.url!, statusCode: code, httpVersion: nil, headerFields: nil)!, cacheStoragePolicy: .notAllowed)
        client?.urlProtocol(self, didLoad: Data(text.utf8))
        client?.urlProtocolDidFinishLoading(self)
    }
    override func stopLoading() {}
}

final class CoreTests: XCTestCase {
    private func api(_ answers: (Int, String)...) -> Jellyfin {
        FakeServer.answers = answers
        FakeServer.asked = []
        FakeServer.bodies = []
        let c = URLSessionConfiguration.ephemeral
        c.protocolClasses = [FakeServer.self]
        return Jellyfin(server: "http://dom:8096", device: Device(name: "iPhone \"Żółty\", 1", id: "id", version: "1"), token: "tajny", userId: "u", http: URLSession(configuration: c))
    }
    private func item(_ json: String) throws -> Item { try JSONDecoder().decode(Item.self, from: Data(json.utf8)) }

    func testAdresSerwera() {
        XCTAssertEqual(normalizeServer(" dom.local:8096/jellyfin/ "), "http://dom.local:8096/jellyfin")
        XCTAssertEqual(normalizeServer("https://x.pl"), "https://x.pl")
        for bad in ["", "   ", "ala ma kota", "ftp://x.pl"] { XCTAssertNil(normalizeServer(bad), bad) }
        XCTAssertEqual(serverCandidates("filmy.x.pl"), ["https://filmy.x.pl", "http://filmy.x.pl"])
        XCTAssertEqual(serverCandidates("https://x.pl/"), ["https://x.pl"])
        XCTAssertEqual(serverCandidates("192.168.1.10:8787"), ["http://192.168.1.10:8787", "https://192.168.1.10:8787"])
        XCTAssertEqual(serverCandidates("192.168.1.10").first, "http://192.168.1.10:8096")
        XCTAssertTrue(isLocal("100.100.1.1"))
        XCTAssertFalse(isLocal("100.200.1.1"))
        XCTAssertFalse(isLocal("172.40.0.1"))
    }

    func testLogowanieWysylaDaneITylkoAscii() async throws {
        let p = try await api((200, #"{"AccessToken":"t","User":{"Id":"u1","Name":"Ala","PrimaryImageTag":null}}"#)).login("Ala", "ha\"sło")
        XCTAssertEqual(p, Profile(server: "http://dom:8096", userId: "u1", userName: "Ala", token: "t", imageTag: nil))
        let body = try JSONSerialization.jsonObject(with: Data(FakeServer.bodies[0].utf8)) as? [String: String]
        XCTAssertEqual(body, ["Username": "Ala", "Pw": "ha\"sło"])
        let header = try XCTUnwrap(FakeServer.asked[0].value(forHTTPHeaderField: "Authorization"))
        XCTAssertTrue(header.hasPrefix("MediaBrowser Client=\"Kinora\", Device=\"iPhone ty 1\""), header)
    }

    func testBledneHasloDajeKod401() async {
        do { _ = try await api((401, "")).login("a", "b"); XCTFail("miał być błąd") } catch { XCTAssertEqual(error as? HttpError, HttpError(code: 401)) }
    }

    func testDziwnePolaNieUkrywajaPozycji() throws {
        let i = try item(#"{"Id":"1","Name":null,"ProductionYear":"??","Genres":null,"UserData":{"PlaybackPositionTicks":6000000000},"RunTimeTicks":12000000000,"CollectionType":"music"}"#)
        XCTAssertEqual(i.name, "")
        XCTAssertNil(i.year)
        XCTAssertEqual(i.watched, 0.5)
        XCTAssertFalse(i.isVideoLibrary)
    }

    func testPlusWSzukaniuNieStajeSieSpacja() async throws {
        _ = try await api((200, #"{"Items":[]}"#)).search("a+b & ż")
        XCTAssertTrue(FakeServer.asked[0].url!.absoluteString.contains("searchTerm=a%2Bb%20%26%20%C5%BC"), FakeServer.asked[0].url!.absoluteString)
    }

    func testOdtwarzanyJestOryginal() throws {
        XCTAssertEqual(try api((200, "")).streamUrl("f", source: "s").absoluteString, "http://dom:8096/Videos/f/stream?static=true&mediaSourceId=s")
        XCTAssertFalse(api((200, "")).playerAuthorization.contains(","))
    }

    func testRaportPozycji() async throws {
        try await api((204, "")).report(.progress, "f", source: "s", seconds: 12.5, paused: true)
        let body = try XCTUnwrap(JSONSerialization.jsonObject(with: Data(FakeServer.bodies[0].utf8)) as? [String: Any])
        XCTAssertEqual(body["PositionTicks"] as? Int, 125_000_000)
        XCTAssertEqual(body["IsPaused"] as? Bool, true)
    }

    func testNapisyNajpierwPasujaceDoPliku() async throws {
        let found = try await api((200, #"[{"Id":"a","DownloadCount":5},{"Id":"b","DownloadCount":9},{"Id":"c","IsHashMatch":true}]"#)).findSubtitles("f", language: "pl")
        XCTAssertEqual(found.map(\.id), ["c", "b", "a"])
        XCTAssertTrue(FakeServer.asked[0].url!.path.hasSuffix("/RemoteSearch/Subtitles/pol"))
    }

    func testPobraneNapisyPoOdswiezeniuNaSerwerze() async throws {
        func film(_ s: String) -> (Int, String) { (200, "{\"Id\":\"f\",\"MediaSources\":[{\"Id\":\"s\",\"MediaStreams\":[\(s)]}]}") }
        let old = #"{"Type":"Subtitle","IsExternal":true,"Index":2,"Path":"/a.srt"}"#
        let moved = #"{"Type":"Subtitle","IsExternal":true,"Index":3,"Path":"/a.srt"}"#
        let new = #"{"Type":"Subtitle","IsExternal":true,"Index":2,"Path":"/b.srt"}"#
        let added = try await api(film(old), (204, ""), film(old), film(new + "," + moved)).addSubtitle("f", source: "s", subtitle: "srt/1 2", pause: 0)
        XCTAssertEqual(added?.path, "/b.srt")
        XCTAssertTrue(FakeServer.asked[1].url!.absoluteString.hasSuffix("/Subtitles/srt%2F1%202"), FakeServer.asked[1].url!.absoluteString)
        let none = try await api(film(old), (204, ""), film(old)).addSubtitle("f", source: "s", subtitle: "x", tries: 2, pause: 0)
        XCTAssertNil(none)
    }

    func testProfileZostajaNaDyskuIMajaOsobneUrzadzenia() {
        let folder = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        let p = Profile(server: "http://x", userId: "u", userName: "Ala", token: "t", imageTag: nil)
        let store = ProfileStore(folder: folder)
        store.save(p)
        store.save(p)
        let again = ProfileStore(folder: folder)
        XCTAssertEqual(again.all, [p])
        XCTAssertEqual(again.device("ala").id, store.device("Ala").id)
        XCTAssertNotEqual(again.device("Ola").id, store.device("Ala").id)
        again.remove(p)
        XCTAssertEqual(ProfileStore(folder: folder).all, [])
    }

    func testTekstyIDrobiazgi() throws {
        XCTAssertEqual(formatTime(3725), "1:02:05")
        XCTAssertEqual(formatTime(.nan), "0:00")
        XCTAssertEqual(formatDuration(92 * 60 * ticksPerSecond), "1 h 32 min")
        XCTAssertEqual(ageLabel("PL-7"), "7+")
        XCTAssertEqual(ageLabel("PG-13"), "PG-13")
        XCTAssertEqual(Settings.playerOptions(audio: "de", subtitles: "no", fill: true), ["alang": "ger,deu,de", "sid": "no", "panscan": "1.0"])
        let list = try [item(#"{"Id":"1"}"#), item(#"{"Id":"2"}"#)]
        XCTAssertEqual(list.following("1")?.id, "2")
        XCTAssertNil(list.following("2"))
        for language in ["pl", "en", "de"] {
            let path = try XCTUnwrap(Bundle.main.path(forResource: language, ofType: "lproj"))
            XCTAssertNotEqual(Bundle(path: path)?.localizedString(forKey: "watch_now", value: nil, table: nil), "watch_now")
        }
        XCTAssertNotNil(Bundle.main.path(forResource: "cacert", ofType: "pem"))
    }
}
