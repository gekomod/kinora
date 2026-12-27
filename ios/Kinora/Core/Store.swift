import CryptoKit
import Foundation
import UIKit

/// Profile i tokeny w prywatnym pliku aplikacji, bez kopii zapasowej. Hasła nie są zapisywane.
final class ProfileStore {
    private struct Saved: Codable { var installId: String; var profiles: [Profile] }
    private let file: URL
    private var saved: Saved

    init(folder: URL? = nil) {
        let folder = folder ?? FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        file = folder.appendingPathComponent("profiles.json")
        saved = (try? JSONDecoder().decode(Saved.self, from: Data(contentsOf: file))) ?? Saved(installId: UUID().uuidString, profiles: [])
        write()
    }

    private func write() {
        guard let data = try? JSONEncoder().encode(saved) else { return }
        try? data.write(to: file, options: [.atomic, .completeFileProtectionUntilFirstUserAuthentication])
        var url = file, values = URLResourceValues()
        values.isExcludedFromBackup = true
        try? url.setResourceValues(values)
    }

    var all: [Profile] { saved.profiles }

    func save(_ p: Profile) {
        if let i = saved.profiles.firstIndex(where: { $0.id == p.id }) { saved.profiles[i] = p } else { saved.profiles.append(p) }
        write()
    }

    func remove(_ p: Profile) {
        saved.profiles.removeAll { $0.id == p.id }
        write()
    }

    /// Osobne id na użytkownika, żeby logowanie jednego profilu nie unieważniało innego.
    func device(_ userName: String) -> Device {
        let hash = SHA256.hash(data: Data(userName.lowercased().utf8)).prefix(6).map { String(format: "%02x", $0) }.joined()
        return Device(name: UIDevice.current.model, id: "\(saved.installId)-\(hash)", version: appVersion)
    }

    func client(_ p: Profile) -> Jellyfin { Jellyfin(server: p.server, device: device(p.userName), token: p.token, userId: p.userId) }
}

let appVersion = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "0"

/// Ustawienia wspólne dla profili na tym urządzeniu.
enum Settings {
    static let languages = ["pl", "en", "de"]
    private static var d: UserDefaults { .standard }
    /// "" (jak w systemie), "pl", "en" albo "de".
    static var language: String { d.string(forKey: "language") ?? "" }
    /// "", "pl", "en" albo "de".
    static var audio: String { d.string(forKey: "audio") ?? "" }
    /// "", "pl", "en", "de" albo "no" (wyłączone).
    static var subtitles: String { d.string(forKey: "subtitles") ?? "" }
    static var autoplay: Bool { d.object(forKey: "autoplay") as? Bool ?? true }
    static var fill: Bool { d.bool(forKey: "fill") }

    static func playerOptions(audio: String = audio, subtitles: String = subtitles, fill: Bool = fill) -> [String: String] {
        let codes = ["pl": "pol,pl", "en": "eng,en", "de": "ger,deu,de"]
        var all: [String: String] = [:]
        if let code = codes[audio] { all["alang"] = code }
        if let code = codes[subtitles] { all["slang"] = code }
        if subtitles == "no" { all["sid"] = "no" }
        if fill { all["panscan"] = "1.0" }
        return all
    }
}

/// Język z ustawień aplikacji, a bez niego pierwszy znany język systemu.
var currentLanguage: String {
    if Settings.languages.contains(Settings.language) { return Settings.language }
    return Bundle.preferredLocalizations(from: Settings.languages, forPreferences: Locale.preferredLanguages).first ?? "en"
}

/// Tekst w wybranym języku. Klucze są te same co w wersji na Androida.
func S(_ key: String, _ arguments: CVarArg...) -> String {
    let bundle = Bundle.main.path(forResource: currentLanguage, ofType: "lproj").flatMap(Bundle.init(path:)) ?? .main
    let text = bundle.localizedString(forKey: key, value: nil, table: nil)
    return arguments.isEmpty ? text : String(format: text, locale: Locale(identifier: currentLanguage), arguments: arguments)
}

var episodeLetter: String { ["pl": "O", "de": "F"][currentLanguage] ?? "E" }
