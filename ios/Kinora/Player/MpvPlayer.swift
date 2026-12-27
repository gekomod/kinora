import AVFoundation
import Libmpv
import UIKit

struct Track: Identifiable, Equatable {
    let id: Int
    let type: String
    let label: String
    let selected: Bool
}

/// MoltenVK ustawia na chwilę rozmiar 1x1, żeby wymusić pokazanie klatki; bez tego obraz miga i może tak zostać.
/// https://github.com/mpv-player/mpv/pull/13651
final class VideoLayer: CAMetalLayer {
    override var drawableSize: CGSize {
        get { super.drawableSize }
        set { if newValue.width > 1, newValue.height > 1 { super.drawableSize = newValue } }
    }

    // Tryb HDR ekranu działa tylko z głównego wątku. Nie czekamy na niego, żeby nie zablokować mpv.
    override var wantsExtendedDynamicRangeContent: Bool {
        get { super.wantsExtendedDynamicRangeContent }
        set {
            if Thread.isMainThread { super.wantsExtendedDynamicRangeContent = newValue } else { DispatchQueue.main.async { self.setHdr(newValue) } }
        }
    }
    private func setHdr(_ on: Bool) { super.wantsExtendedDynamicRangeContent = on }
}

/// Cienka otoczka na mpv. Stan zmienia się na głównym wątku, a wywołania mpv idą przez jedną kolejkę,
/// bo mpv potrafi czekać na ekran i zablokowałby interfejs.
final class MpvPlayer: ObservableObject {
    @Published private(set) var position: Double
    @Published private(set) var duration = 0.0
    @Published private(set) var paused = false
    @Published private(set) var buffering = true
    @Published private(set) var loaded = false
    @Published private(set) var failed = false
    @Published private(set) var tracks: [Track] = []
    var onFinished: () -> Void = {}

    let layer = VideoLayer()
    private let queue = DispatchQueue(label: "mpv", qos: .userInitiated)
    private var mpv: OpaquePointer?  // tylko w kolejce
    private var alive = true  // tylko na głównym wątku
    private let url: URL
    private let options: [(String, String)]
    private let subtitles: [(URL, String)]
    private var started = false
    private var hidden = false

    init(url: URL, authorization: String, start: Double, subtitles: [(URL, String)], preferences: [String: String]) {
        self.url = url
        self.subtitles = subtitles
        position = start
        var o = [
            ("vo", "gpu-next"), ("gpu-api", "vulkan"), ("gpu-context", "moltenvk"),
            // Najpierw sprzęt, w razie porażki dekodowanie programowe.
            ("hwdec", "videotoolbox"), ("profile", "fast"), ("video-rotate", "no"),
            ("http-header-fields", "Authorization: \(authorization)"),
            ("demuxer-max-bytes", "64MiB"), ("demuxer-max-back-bytes", "32MiB"), ("network-timeout", "30"),
            ("sub-font", "Helvetica Neue"), ("idle", "yes"), ("start", String(start)),
        ]
        #if targetEnvironment(simulator)
        o.append(("hwdec", "no"))
        #endif
        #if DEBUG
        // Tylko testy w symulatorze: szczegóły, gdy film się nie wczyta.
        if let log = UserDefaults.standard.string(forKey: "mpvLog") { o.append(("log-file", log)) }
        #endif
        if let ca = Bundle.main.path(forResource: "cacert", ofType: "pem") { o += [("tls-verify", "yes"), ("tls-ca-file", ca)] }
        options = o + preferences.map { ($0.key, $0.value) }
        layer.framebufferOnly = true
        layer.backgroundColor = UIColor.black.cgColor
    }

    /// Startuje, gdy warstwa ma już rozmiar.
    func start() {
        guard !started, alive else { return }
        started = true
        queue.async { [self] in
            guard let h = mpv_create() else { return fail() }
            mpv = h
            mpv_request_log_messages(h, "no")  // logi mogłyby zawierać adresy i nagłówki
            var wid = Int64(Int(bitPattern: Unmanaged.passUnretained(layer).toOpaque()))
            mpv_set_option(h, "wid", MPV_FORMAT_INT64, &wid)
            for (name, value) in options { mpv_set_option_string(h, name, value) }
            guard mpv_initialize(h) >= 0 else { return fail() }
            for name in ["time-pos", "duration"] { mpv_observe_property(h, 0, name, MPV_FORMAT_DOUBLE) }
            for name in ["pause", "paused-for-cache"] { mpv_observe_property(h, 0, name, MPV_FORMAT_FLAG) }
            for name in ["track-list/count", "aid", "sid"] { mpv_observe_property(h, 0, name, MPV_FORMAT_STRING) }
            mpv_set_wakeup_callback(h, { context in
                guard let context else { return }
                let player = Unmanaged<MpvPlayer>.fromOpaque(context).takeUnretainedValue()
                player.queue.async { player.readEvents() }
            }, Unmanaged.passUnretained(self).toOpaque())
            command(["loadfile", url.absoluteString])
        }
    }

    private func fail() { publish { $0.failed = true } }

    private func publish(_ change: @escaping (MpvPlayer) -> Void) {
        DispatchQueue.main.async { if self.alive { change(self) } }
    }

    // MARK: sterowanie (z głównego wątku)

    private func run(_ block: @escaping () -> Void) { if alive { queue.async(execute: block) } }
    func set(_ name: String, _ value: String) { run { self.write(name, value) } }

    func togglePause() { set("pause", paused ? "no" : "yes") }
    func pause() { set("pause", "yes") }
    func fill(_ on: Bool) { set("panscan", on ? "1.0" : "0.0") }
    func select(_ type: String, _ id: Int?) { set(type == "audio" ? "aid" : "sid", id.map(String.init) ?? "no") }
    func seek(to seconds: Double) {
        guard loaded else { return }
        let target = min(max(seconds, 0), max(duration - 1, 0))
        position = target
        run { self.command(["seek", String(target), "absolute"]) }
    }
    func seek(by seconds: Double) { seek(to: position + seconds) }

    /// Dołącza napisy w trakcie filmu i od razu je włącza. Fałsz, gdy nie dało się ich wczytać.
    func addSubtitle(_ url: URL, _ title: String) async -> Bool {
        await withCheckedContinuation { done in
            queue.async { done.resume(returning: self.command(["sub-add", url.absoluteString, "select", title])) }
        }
    }

    /// W tle iOS odbiera dostęp do ekranu, więc wyłączamy obraz; po powrocie film czeka na pauzie.
    func background(_ on: Bool) {
        guard on != hidden else { return }
        hidden = on
        if on { pause() }
        set("vid", on ? "no" : "auto")
    }

    func release() {
        guard alive else { return }
        alive = false
        onFinished = {}
        // Domknięcie trzyma self i warstwę, dopóki mpv naprawdę się nie skończy.
        queue.async { [self] in
            guard let h = mpv else { return }
            mpv = nil
            mpv_set_wakeup_callback(h, nil, nil)
            mpv_terminate_destroy(h)
            DispatchQueue.main.async { _ = self.layer }
        }
    }

    // MARK: mpv (tylko w kolejce)

    private func write(_ name: String, _ value: String) { if let mpv { mpv_set_property_string(mpv, name, value) } }

    @discardableResult private func command(_ arguments: [String]) -> Bool {
        guard let mpv else { return false }
        let copies = arguments.map { strdup($0) }
        defer { copies.forEach { free($0) } }
        var pointers = copies.map { UnsafePointer<CChar>($0) } + [nil]
        return mpv_command(mpv, &pointers) >= 0
    }

    private func read(_ name: String) -> String? {
        guard let mpv, let text = mpv_get_property_string(mpv, name) else { return nil }
        defer { mpv_free(text) }
        return String(cString: text)
    }

    private func readTracks() -> [Track] {
        (0..<(Int(read("track-list/count") ?? "") ?? 0)).compactMap { i in
            guard let type = read("track-list/\(i)/type"), let id = Int(read("track-list/\(i)/id") ?? "") else { return nil }
            let label = ["lang", "title", "codec"].compactMap { read("track-list/\(i)/\($0)") }.joined(separator: " · ")
            return Track(id: id, type: type, label: label.isEmpty ? "#\(id)" : label, selected: read("track-list/\(i)/selected") == "yes")
        }
    }

    private func readEvents() {
        while let h = mpv, let event = mpv_wait_event(h, 0)?.pointee, event.event_id != MPV_EVENT_NONE {
            switch event.event_id {
            case MPV_EVENT_PROPERTY_CHANGE:
                guard let p = event.data?.assumingMemoryBound(to: mpv_event_property.self).pointee else { break }
                changed(String(cString: p.name), p)
            case MPV_EVENT_FILE_LOADED:
                for (url, title) in subtitles { command(["sub-add", url.absoluteString, "auto", title]) }
                let list = readTracks()
                publish { $0.loaded = true; $0.buffering = false; $0.tracks = list }
            case MPV_EVENT_END_FILE:
                guard let end = event.data?.assumingMemoryBound(to: mpv_event_end_file.self).pointee else { break }
                if end.reason == MPV_END_FILE_REASON_ERROR { fail() }
                // Zerwane połączenie potrafi wyglądać jak koniec pliku.
                if end.reason == MPV_END_FILE_REASON_EOF {
                    publish { p in
                        if p.loaded, p.duration <= 0 || p.position > p.duration * 0.9 { p.onFinished() } else { p.failed = true }
                    }
                }
            default: break
            }
        }
    }

    private func changed(_ name: String, _ p: mpv_event_property) {
        switch p.format {
        case MPV_FORMAT_DOUBLE:
            guard let value = p.data?.assumingMemoryBound(to: Double.self).pointee else { return }
            publish { if name == "duration" { $0.duration = value } else if $0.loaded { $0.position = value } }
        case MPV_FORMAT_FLAG:
            guard let value = p.data?.assumingMemoryBound(to: CInt.self).pointee else { return }
            publish { if name == "pause" { $0.paused = value != 0 } else { $0.buffering = value != 0 } }
        case MPV_FORMAT_STRING:
            let list = readTracks()
            publish { $0.tracks = list }
        default: break
        }
    }
}
