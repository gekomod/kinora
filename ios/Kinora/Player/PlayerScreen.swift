import AVFoundation
import SwiftUI

struct PlayRequest: Identifiable, Equatable {
    let itemId: String
    let fromStart: Bool
    var id: String { itemId }
}

/// Wczytuje pozycję, a potem oddaje ją odtwarzaczowi.
struct PlayerScreen: View {
    let api: Jellyfin
    let request: PlayRequest
    let onExit: () -> Void
    let onNext: (String) -> Void

    var body: some View {
        ZStack {
            Color.black.ignoresSafeArea()
            Load(id: request.itemId, onBack: onExit, load: { try await api.item(request.itemId) }) { item in
                if let playback = Playback(api: api, item: item, fromStart: request.fromStart) {
                    PlayerView(playback: playback, onExit: onExit, onNext: onNext)
                } else {
                    PlayerFailure(onExit: onExit)
                }
            }
        }
        .statusBarHidden()
        .persistentSystemOverlays(.hidden)
        .onAppear { Orientation.landscape(true); UIApplication.shared.isIdleTimerDisabled = true }
        .onDisappear { Orientation.landscape(false); UIApplication.shared.isIdleTimerDisabled = false }
    }
}

private struct PlayerFailure: View {
    let onExit: () -> Void
    var body: some View {
        VStack(spacing: 16) {
            Text(S("error_play")).foregroundColor(.white).multilineTextAlignment(.center).accessibilityIdentifier("playError")
            PillButton(S("back"), action: onExit)
        }.padding()
    }
}

/// Jeden seans: odtwarzacz i zgłaszanie postępu na serwer.
@MainActor
final class Playback: ObservableObject {
    let api: Jellyfin
    let item: Item
    let source: String
    let player: MpvPlayer
    private var reports: Task<Void, Never>?
    private var closed = false

    init?(api: Jellyfin, item: Item, fromStart: Bool) {
        guard let media = item.mediaSources.first, let url = try? api.streamUrl(item.id, source: media.id) else { return nil }
        self.api = api
        self.item = item
        source = media.id
        let subtitles = media.streams.filter { $0.type == "Subtitle" && $0.isExternal }.compactMap { s in
            (try? api.subtitleUrl(item.id, source: media.id, s)).map { ($0, s.title ?? s.language ?? "sub") }
        }
        player = MpvPlayer(url: url, authorization: api.playerAuthorization, start: fromStart ? 0 : item.resumeTicks / ticksPerSecond,
                           subtitles: subtitles, preferences: Settings.playerOptions())
    }

    /// Raport nie może zostać anulowany razem z ekranem; krótkie zadanie w tle pozwala go dokończyć po wyjściu z aplikacji.
    func report(_ kind: Jellyfin.Report) {
        guard player.loaded else { return }  // bez wczytanego pliku nie nadpisujemy zapisanej pozycji
        let (seconds, paused) = (player.position, player.paused)
        let task = UIApplication.shared.beginBackgroundTask()
        Task {
            try? await api.report(kind, item.id, source: source, seconds: seconds, paused: paused)
            UIApplication.shared.endBackgroundTask(task)
        }
    }

    func loaded() {
        guard reports == nil, !closed else { return }
        report(.start)
        reports = Task { [weak self] in
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 10_000_000_000)
                if !Task.isCancelled { self?.report(.progress) }
            }
        }
    }

    func close() {
        guard !closed else { return }
        closed = true
        reports?.cancel()
        report(.stop)
        player.release()
    }

    /// Następny odcinek sezonu, jeśli włączone jest automatyczne odtwarzanie.
    func next() async -> String? {
        guard Settings.autoplay, item.type == "Episode", let series = item.seriesId, let season = item.seasonId else { return nil }
        return try? await api.episodes(series, season: season).following(item.id)?.id
    }

    func download(_ subtitle: RemoteSubtitle) async throws -> Bool {
        guard let added = try await api.addSubtitle(item.id, source: source, subtitle: subtitle.id) else { return false }
        player.addSubtitle(try api.subtitleUrl(item.id, source: source, added), added.title ?? added.language ?? subtitle.name)
        return true
    }
}

private struct VideoSurface: UIViewRepresentable {
    let player: MpvPlayer

    final class Surface: UIView {
        let player: MpvPlayer
        init(_ player: MpvPlayer) {
            self.player = player
            super.init(frame: .zero)
            backgroundColor = .black
            layer.addSublayer(player.layer)
        }
        required init?(coder: NSCoder) { nil }
        override func layoutSubviews() {
            super.layoutSubviews()
            guard bounds.width > 1, bounds.height > 1 else { return }
            let scale = window?.screen.nativeScale ?? UIScreen.main.nativeScale
            CATransaction.begin()
            CATransaction.setDisableActions(true)
            player.layer.contentsScale = scale
            player.layer.frame = bounds
            player.layer.drawableSize = CGSize(width: bounds.width * scale, height: bounds.height * scale)
            CATransaction.commit()
            player.start()
        }
    }

    func makeUIView(context: Context) -> Surface { Surface(player) }
    func updateUIView(_ view: Surface, context: Context) {}
}

private enum Sheet: String, Identifiable { case audio, sub, search; var id: String { rawValue } }

/// Po ilu nanosekundach chowa się pasek. Testy w symulatorze są wolniejsze od palca i podają -hideAfter.
private let hideAfter: UInt64 = {
    #if DEBUG
    let test = UserDefaults.standard.integer(forKey: "hideAfter")
    if test > 0 { return UInt64(test) * 1_000_000_000 }
    #endif
    return 5_000_000_000
}()

private struct PlayerView: View {
    @StateObject private var playback: Playback
    @ObservedObject private var player: MpvPlayer
    let onExit: () -> Void
    let onNext: (String) -> Void
    @Environment(\.scenePhase) private var phase
    @State private var controls = true
    @State private var locked = false
    @State private var fill = Settings.fill
    @State private var sheet: Sheet?
    @State private var activity = 0
    @State private var drag: Double?
    @State private var brightness: CGFloat?
    @State private var systemBrightness = UIScreen.main.brightness

    init(playback: Playback, onExit: @escaping () -> Void, onNext: @escaping (String) -> Void) {
        _playback = StateObject(wrappedValue: playback)
        player = playback.player
        self.onExit = onExit
        self.onNext = onNext
    }

    private struct HideKey: Equatable { let controls, paused, sheet: Bool; let activity: Int }

    var body: some View {
        ZStack {
            VideoSurface(player: player).ignoresSafeArea()
            GeometryReader { box in
                Color.clear.contentShape(Rectangle())
                    .gesture(drags(box.size))
                    .onTapGesture(count: 2) { point in
                        if !locked { player.seek(by: point.x < box.size.width / 2 ? -10 : 10); activity += 1 }
                    }
                    .onTapGesture { controls.toggle() }
            }.ignoresSafeArea().accessibilityElement().accessibilityIdentifier("video")
            if player.buffering && !player.failed { ProgressView().tint(.white).scaleEffect(1.6).allowsHitTesting(false) }
            if let drag {
                Text("\(formatTime(drag)) / \(formatTime(player.duration))").font(.title2.monospacedDigit().bold())
                    .padding(.horizontal, 18).padding(.vertical, 10).background(.black.opacity(0.7), in: Capsule()).allowsHitTesting(false)
            }
            if player.failed {
                Color.black.ignoresSafeArea()
                PlayerFailure(onExit: leave)
            } else if controls {
                if locked { unlock } else { panel }
            }
        }
        .foregroundColor(.white)
        .task(id: HideKey(controls: controls, paused: player.paused, sheet: sheet != nil, activity: activity)) {
            guard controls, !player.paused, sheet == nil else { return }
            try? await Task.sleep(nanoseconds: hideAfter)
            if !Task.isCancelled { withAnimation { controls = false } }
        }
        .sheet(item: $sheet) { kind in
            switch kind {
            case .search: SubtitleSearch(playback: playback) { sheet = nil }
            default: TrackMenu(player: player, type: kind.rawValue, onSearch: { sheet = .search }, onClose: { sheet = nil })
            }
        }
        .onAppear(perform: begin)
        .onDisappear {
            playback.close()
            if brightness != nil { UIScreen.main.brightness = systemBrightness }
        }
        .onChange(of: player.loaded) { if $0 { playback.loaded() } }
        .onChange(of: player.paused) { _ in playback.report(.progress) }
        .onChange(of: phase) { now in
            if now == .background { playback.report(.progress); player.background(true) }
            if now == .active { player.background(false) }
        }
        .onReceive(NotificationCenter.default.publisher(for: AVAudioSession.interruptionNotification)) { note in
            if note.userInfo?[AVAudioSessionInterruptionTypeKey] as? UInt == AVAudioSession.InterruptionType.began.rawValue { player.pause() }
        }
        .onReceive(NotificationCenter.default.publisher(for: AVAudioSession.routeChangeNotification)) { note in
            // Odłączone słuchawki: pauza, żeby film nie zaczął grać z głośnika.
            if note.userInfo?[AVAudioSessionRouteChangeReasonKey] as? UInt == AVAudioSession.RouteChangeReason.oldDeviceUnavailable.rawValue {
                DispatchQueue.main.async { player.pause() }
            }
        }
    }

    private func begin() {
        let session = AVAudioSession.sharedInstance()
        try? session.setCategory(.playback, mode: .moviePlayback)
        try? session.setActive(true)
        player.onFinished = {
            Task {
                if let next = await playback.next() { playback.close(); onNext(next) } else { leave() }
            }
        }
    }

    private func leave() {
        playback.close()
        try? AVAudioSession.sharedInstance().setActive(false, options: .notifyOthersOnDeactivation)
        onExit()
    }

    /// W poziomie przewijanie (cała szerokość to 3 minuty), w pionie po lewej jasność.
    private func drags(_ size: CGSize) -> some Gesture {
        DragGesture(minimumDistance: 24)
            .onChanged { g in
                guard !locked, player.loaded else { return }
                let (dx, dy) = (g.translation.width, g.translation.height)
                if brightness == nil || drag != nil, abs(dx) > abs(dy) || drag != nil {
                    drag = min(max(player.position + Double(dx / size.width) * 180, 0), player.duration)
                } else if g.startLocation.x < size.width / 2 {
                    let from = brightness ?? UIScreen.main.brightness
                    brightness = from
                    UIScreen.main.brightness = min(max(from - dy / size.height, 0.01), 1)
                }
            }
            .onEnded { _ in
                if let drag { player.seek(to: drag) }
                drag = nil
                if brightness != nil { brightness = UIScreen.main.brightness }
            }
    }

    private var unlock: some View {
        VStack {
            Spacer()
            HStack { RoundButton("lock.open", S("lock"), size: 56) { locked = false }; Spacer() }
        }.padding(24)
    }

    private var panel: some View {
        ZStack {
            LinearGradient(stops: [.init(color: .black.opacity(0.8), location: 0), .init(color: .clear, location: 0.3),
                                   .init(color: .clear, location: 0.65), .init(color: .black.opacity(0.9), location: 1)],
                           startPoint: .top, endPoint: .bottom).ignoresSafeArea().allowsHitTesting(false)
            VStack {
                HStack(spacing: 14) {
                    RoundButton("chevron.left", S("back"), action: leave).accessibilityIdentifier("playerBack")
                    VStack(alignment: .leading, spacing: 2) {
                        TitleArt(url: playback.api.logo(playback.item), name: playback.item.seriesName ?? playback.item.name, height: 48, font: .title3.bold())
                        if playback.item.type == "Episode" { Text(playback.item.label(letter: episodeLetter)).font(.footnote).lineLimit(1) }
                    }
                    Spacer()
                }
                Spacer()
                SeekBar(player: player) { activity += 1 }
                HStack(spacing: 14) {
                    RoundButton("lock", S("lock")) { locked = true }
                    RoundButton("waveform", S("audio")) { sheet = .audio }.accessibilityIdentifier("audioMenu")
                    RoundButton("captions.bubble", S("subtitles")) { sheet = .sub }.accessibilityIdentifier("subMenu")
                    RoundButton(fill ? "arrow.down.right.and.arrow.up.left" : "arrow.up.left.and.arrow.down.right", S("aspect")) {
                        fill.toggle()
                        player.fill(fill)
                        activity += 1
                    }
                    Spacer()
                }
            }.padding(.horizontal, 24).padding(.vertical, 14)
            HStack(spacing: 40) {
                RoundButton("gobackward.10", "-10 s", size: 56) { player.seek(by: -10); activity += 1 }
                RoundButton(player.paused ? "play.fill" : "pause.fill", "Play", size: 76) { player.togglePause(); activity += 1 }
                    .accessibilityIdentifier("playpause").accessibilityValue(player.paused ? "paused" : "playing")
                RoundButton("goforward.10", "+10 s", size: 56) { player.seek(by: 10); activity += 1 }
            }
        }
    }
}

private struct SeekBar: View {
    @ObservedObject var player: MpvPlayer
    let onUse: () -> Void
    @State private var scrub: Double?

    var body: some View {
        let fraction = scrub ?? min(max(player.position / max(player.duration, 1), 0), 1)
        HStack(spacing: 14) {
            Text(formatTime(fraction * player.duration)).font(.footnote.monospacedDigit()).accessibilityIdentifier("position")
            GeometryReader { box in
                ZStack(alignment: .leading) {
                    Capsule().fill(.white.opacity(0.4)).frame(height: 4)
                    Capsule().fill(Palette.accentLight).frame(width: box.size.width * fraction, height: 4)
                    Circle().fill(.white).frame(width: scrub == nil ? 14 : 22).offset(x: box.size.width * fraction - (scrub == nil ? 7 : 11))
                }
                .frame(maxHeight: .infinity).contentShape(Rectangle())
                .gesture(DragGesture(minimumDistance: 0)
                    .onChanged { scrub = min(max($0.location.x / box.size.width, 0), 1); onUse() }
                    .onEnded { _ in
                        if let scrub { player.seek(to: scrub * player.duration) }
                        scrub = nil
                        onUse()
                    })
            }.frame(height: 40).accessibilityElement().accessibilityIdentifier("seek")
            Text(formatTime(player.duration)).font(.footnote.monospacedDigit())
        }
    }
}

private struct TrackMenu: View {
    @ObservedObject var player: MpvPlayer
    let type: String
    let onSearch: () -> Void
    let onClose: () -> Void

    var body: some View {
        let tracks = player.tracks.filter { $0.type == type }
        SheetFrame(title: S(type == "audio" ? "audio" : "subtitles"), onClose: onClose) {
            List {
                if type == "sub" { row(S("off"), !tracks.contains(where: \.selected)) { player.select(type, nil); onClose() } }
                ForEach(tracks) { t in row(t.label, t.selected) { player.select(type, t.id); onClose() } }
                if type == "sub" {
                    Button(action: onSearch) { Label(S("subs_search"), systemImage: "magnifyingglass") }.accessibilityIdentifier("subsSearch")
                        .listRowBackground(Palette.panel)
                }
            }.scrollContentBackground(.hidden)
        }
    }

    private func row(_ label: String, _ on: Bool, _ action: @escaping () -> Void) -> some View {
        Button(action: action) {
            HStack { Text(label).foregroundColor(.white); Spacer(); if on { Image(systemName: "checkmark").foregroundColor(Palette.accentLight) } }
        }.listRowBackground(Palette.panel).accessibilityAddTraits(on ? .isSelected : [])
    }
}
