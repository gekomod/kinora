import SwiftUI
import UIKit

enum Palette {
    static let night = Color(red: 0x0B / 255, green: 0x12 / 255, blue: 0x17 / 255)
    static let panel = Color(red: 0x17 / 255, green: 0x24 / 255, blue: 0x2D / 255)
    static let accent = Color(red: 0x4D / 255, green: 0xB6 / 255, blue: 0xAC / 255)
    static let accentLight = Color(red: 0x7F / 255, green: 0xD6 / 255, blue: 0xC9 / 255)
    static let line = Color(red: 0x8F / 255, green: 0xB8 / 255, blue: 0xC0 / 255).opacity(0.3)
    static let muted = Color(red: 0xA7 / 255, green: 0xBA / 255, blue: 0xC2 / 255)
    static let gold = Color(red: 1, green: 0xC8 / 255, blue: 0x3D / 255)
    static let brush = LinearGradient(colors: [Color(red: 0x23 / 255, green: 0x86 / 255, blue: 0x7F / 255), Color(red: 0x1D / 255, green: 0x5F / 255, blue: 0x74 / 255)],
                                      startPoint: .topLeading, endPoint: .bottomTrailing)
}

/// Litera K z trzech płaszczyzn.
struct LogoMark: View {
    private struct Shard: Shape {
        let points: [(CGFloat, CGFloat)]
        func path(in r: CGRect) -> Path {
            Path { p in p.addLines(points.map { CGPoint(x: r.width * $0.0, y: r.height * $0.1) }); p.closeSubpath() }
        }
    }
    var body: some View {
        ZStack {
            Shard(points: [(0.18, 0), (0.42, 0), (0.22, 1), (0, 1)]).fill(Palette.brush)
            Shard(points: [(0.68, 0), (1, 0), (0.55, 0.5), (0.3, 0.55)]).fill(Palette.accentLight)
            Shard(points: [(0.3, 0.55), (0.55, 0.48), (0.9, 1), (0.58, 1)]).fill(Palette.accent)
        }.aspectRatio(100 / 84, contentMode: .fit).accessibilityHidden(true)
    }
}

struct PillButton: View {
    let text: String, icon: String?, primary: Bool, action: () -> Void
    init(_ text: String, icon: String? = nil, primary: Bool = true, action: @escaping () -> Void) {
        self.text = text; self.icon = icon; self.primary = primary; self.action = action
    }
    var body: some View {
        Button(action: action) {
            HStack(spacing: 8) { if let icon { Image(systemName: icon) }; Text(text).lineLimit(2).minimumScaleFactor(0.8) }
                .font(.subheadline.weight(.semibold)).foregroundColor(.white).padding(.horizontal, 20).frame(minHeight: 48)
                .background { if primary { Capsule().fill(Palette.brush) } else { Capsule().fill(Palette.panel.opacity(0.7)) } }
                .overlay(Capsule().stroke(primary ? Palette.accentLight : Palette.line))
        }.buttonStyle(.plain)
    }
}

struct RoundButton: View {
    let icon: String, label: String, size: CGFloat, action: () -> Void
    init(_ icon: String, _ label: String, size: CGFloat = 46, action: @escaping () -> Void) {
        self.icon = icon; self.label = label; self.size = size; self.action = action
    }
    var body: some View {
        Button(action: action) {
            Image(systemName: icon).font(.system(size: size * 0.42)).frame(width: size, height: size)
                .background(Circle().fill(Palette.panel.opacity(0.55))).contentShape(Circle())
        }.buttonStyle(.plain).foregroundColor(.white).accessibilityLabel(label)
    }
}

/// Okno z tytułem i przyciskiem „Gotowe”.
struct SheetFrame<Content: View>: View {
    let title: String
    let onClose: () -> Void
    @ViewBuilder let content: () -> Content
    var body: some View {
        NavigationStack {
            content().frame(maxWidth: .infinity, maxHeight: .infinity).background(Palette.night)
                .navigationTitle(title).navigationBarTitleDisplayMode(.inline)
                .toolbar { ToolbarItem(placement: .confirmationAction) { Button(S("done"), action: onClose) } }
        }.preferredColorScheme(.dark).tint(Palette.accentLight)
    }
}

// MARK: obrazki

/// Obrazki z pamięcią podręczną: w pamięci już zdekodowane, na dysku tak, jak przyszły.
final class ImageStore {
    static let shared = ImageStore()
    private let memory = NSCache<NSURL, UIImage>()
    private let http: URLSession = {
        let c = URLSessionConfiguration.default
        c.urlCache = URLCache(memoryCapacity: 0, diskCapacity: 300 << 20)
        c.requestCachePolicy = .returnCacheDataElseLoad
        c.httpCookieStorage = nil
        return URLSession(configuration: c)
    }()
    private init() { memory.totalCostLimit = 120 << 20 }

    func ready(_ url: URL) -> UIImage? { memory.object(forKey: url as NSURL) }

    func load(_ url: URL) async -> UIImage? {
        if let image = ready(url) { return image }
        guard let (data, response) = try? await http.data(from: url), (response as? HTTPURLResponse)?.statusCode == 200,
              let image = await UIImage(data: data)?.byPreparingForDisplay() else { return nil }
        memory.setObject(image, forKey: url as NSURL, cost: Int(image.size.width * image.size.height * 4))
        return image
    }
}

struct Picture: View {
    let url: URL?
    var fit = false
    var onFail: () -> Void = {}
    @State private var image: UIImage?

    var body: some View {
        let shown = image ?? url.flatMap(ImageStore.shared.ready)
        Group {
            if let shown {
                if fit { Image(uiImage: shown).resizable().scaledToFit() }
                // Nakładka, żeby duży obrazek nie rozpychał układu.
                else { Color.clear.overlay(Image(uiImage: shown).resizable().scaledToFill()).clipped() }
            } else { Color.clear }
        }
        .task(id: url) {
            image = nil
            guard let url else { return }
            image = await ImageStore.shared.load(url)
            if image == nil && !Task.isCancelled { onFail() }
        }
    }
}

/// Logo tytułu, a gdy go nie ma lub się nie wczyta, zwykły napis.
struct TitleArt: View {
    let url: URL?
    let name: String
    let height: CGFloat
    let font: Font
    @State private var failed = false
    var body: some View {
        if let url, !failed {
            Picture(url: url, fit: true) { failed = true }.frame(maxWidth: 280, maxHeight: height, alignment: .leading).accessibilityLabel(name)
        } else {
            Text(name).font(font).lineLimit(2).multilineTextAlignment(.leading)
        }
    }
}

// MARK: wczytywanie

/// Wczytuje dane i pokazuje postęp albo błąd z przyciskiem ponowienia.
struct Load<ID: Equatable, Value, Content: View>: View {
    let id: ID
    var onBack: (() -> Void)?
    let load: () async throws -> Value
    @ViewBuilder let content: (Value) -> Content
    @EnvironmentObject private var app: AppState
    @State private var value: Value?
    @State private var failed = false
    @State private var attempt = 0
    private struct Try: Equatable { let id: ID; let attempt: Int }

    var body: some View {
        ZStack {
            if let value { content(value) } else if failed {
                VStack(spacing: 14) {
                    Text(S("error_network"))
                    PillButton(S("retry")) { failed = false; attempt += 1 }
                    if let onBack { PillButton(S("back"), primary: false, action: onBack) }
                }.foregroundColor(.white)
            } else { ProgressView().tint(Palette.accent).scaleEffect(1.4) }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .task(id: Try(id: id, attempt: attempt)) {
            guard value == nil else { return }
            await fetch()
        }
    }

    private func fetch() async {
        do { value = try await load() } catch {
            guard !Task.isCancelled else { return }
            if (error as? HttpError)?.code == 401 { app.expired() } else { failed = true }
        }
    }
}

// MARK: kafelki

struct Tile: View {
    let api: Jellyfin
    let item: Item
    var body: some View {
        ZStack(alignment: .bottom) {
            Palette.panel
            Text(item.name).font(.caption).foregroundColor(Palette.muted).multilineTextAlignment(.center).padding(6).frame(maxHeight: .infinity)
            Picture(url: api.poster(item))
            if let watched = item.watched { ProgressLine(value: watched).padding(6) }
            if item.userData?.played == true {
                Image(systemName: "checkmark.circle.fill").foregroundColor(Palette.accentLight).padding(6)
                    .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topTrailing)
            }
        }
        .aspectRatio(2 / 3, contentMode: .fit).clipShape(RoundedRectangle(cornerRadius: 12))
        .accessibilityElement(children: .ignore).accessibilityLabel(item.label(letter: episodeLetter)).accessibilityAddTraits(.isButton)
    }
}

struct ProgressLine: View {
    let value: Double
    var body: some View {
        GeometryReader { box in
            ZStack(alignment: .leading) { Capsule().fill(.white.opacity(0.5)); Capsule().fill(Palette.accent).frame(width: box.size.width * value) }
        }.frame(height: 4)
    }
}
