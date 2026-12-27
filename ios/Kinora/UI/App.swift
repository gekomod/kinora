import SwiftUI

@main
struct KinoraApp: App {
    @UIApplicationDelegateAdaptor(AppDelegate.self) private var delegate
    @StateObject private var app = AppState()
    @AppStorage("language") private var language = ""

    var body: some Scene {
        WindowGroup {
            Root().environmentObject(app).id(language).preferredColorScheme(.dark).tint(Palette.accentLight)
        }
    }
}

final class AppDelegate: NSObject, UIApplicationDelegate {
    static var mask: UIInterfaceOrientationMask = .allButUpsideDown
    func application(_ application: UIApplication, supportedInterfaceOrientationsFor window: UIWindow?) -> UIInterfaceOrientationMask {
        UIDevice.current.userInterfaceIdiom == .pad ? .all : Self.mask
    }
}

enum Orientation {
    /// Film na iPhonie zawsze w poziomie; iPad zostaje tak, jak jest trzymany.
    static func landscape(_ on: Bool) {
        guard UIDevice.current.userInterfaceIdiom == .phone else { return }
        AppDelegate.mask = on ? .landscape : .allButUpsideDown
        for case let scene as UIWindowScene in UIApplication.shared.connectedScenes {
            for window in scene.windows {
                var top = window.rootViewController
                while let c = top { c.setNeedsUpdateOfSupportedInterfaceOrientations(); top = c.presentedViewController }
            }
            scene.requestGeometryUpdate(.iOS(interfaceOrientations: on ? .landscape : .portrait)) { _ in }
        }
    }
}

@MainActor
final class AppState: ObservableObject {
    enum Entry: Equatable { case profiles, login(server: String, name: String), home }

    let store = ProfileStore()
    @Published private(set) var profiles: [Profile]
    @Published private(set) var profile: Profile?
    @Published private(set) var api: Jellyfin?
    @Published var entry: Entry
    @Published var playing: PlayRequest?
    /// Rośnie po zamknięciu odtwarzacza, żeby ekrany odświeżyły postęp.
    @Published private(set) var played = 0
    /// Konto z odznaczonym „zapamiętaj mnie” żyje tylko do zamknięcia aplikacji.
    private var session: Profile?

    init() {
        #if DEBUG
        // Testy interfejsu zaczynają od czystej aplikacji.
        if ProcessInfo.processInfo.arguments.contains("-reset") {
            store.all.forEach(store.remove)
            if let id = Bundle.main.bundleIdentifier { UserDefaults.standard.removePersistentDomain(forName: id) }
        }
        #endif
        profiles = store.all
        entry = store.all.isEmpty ? .login(server: "", name: "") : .profiles
    }

    private func refresh() { profiles = store.all + (session.map { [$0] } ?? []) }

    func enter(_ p: Profile) {
        profile = p
        api = store.client(p)
        entry = .home
    }

    func signedIn(_ p: Profile, remember: Bool) {
        if remember {
            store.save(p)
            if session?.id == p.id { session = nil }
        } else { session = p }
        refresh()
        enter(p)
    }

    func remove(_ p: Profile) {
        store.remove(p)
        if session?.id == p.id { session = nil }
        refresh()
        if profiles.isEmpty { entry = .login(server: p.server, name: "") }
    }

    func leave() {
        profile = nil
        api = nil
        playing = nil
        entry = profiles.isEmpty ? .login(server: "", name: "") : .profiles
    }

    /// Token wygasł: usuwamy profil i prosimy o hasło ponownie.
    func expired() {
        guard let p = profile else { return }
        store.remove(p)
        session = nil
        refresh()
        profile = nil
        api = nil
        playing = nil
        entry = .login(server: p.server, name: p.userName)
    }

    func play(_ id: String, fromStart: Bool = false) { playing = PlayRequest(itemId: id, fromStart: fromStart) }
    func stopped() { playing = nil; played += 1 }
}

struct Root: View {
    @EnvironmentObject private var app: AppState

    var body: some View {
        ZStack {
            Palette.night.ignoresSafeArea()
            switch app.entry {
            case .profiles: ProfilesScreen()
            case let .login(server, name): LoginScreen(server: server, name: name).id(server + "|" + name)
            case .home: if let api = app.api { Main(api: api) }
            }
            if let api = app.api, let request = app.playing {
                PlayerScreen(api: api, request: request, onExit: app.stopped) { app.play($0, fromStart: true) }
                    .id(request.id).transition(.opacity).zIndex(1)
            }
        }.foregroundColor(.white)
    }
}

enum Place: Hashable {
    case detail(String)
    case library(id: String?, name: String, collection: String?, sort: Sort)
    case favorites
}

struct Main: View {
    let api: Jellyfin
    @EnvironmentObject private var app: AppState
    @State private var tab = 0

    var body: some View {
        TabView(selection: $tab) {
            page { HomeScreen(api: api) }.tabItem { Label(S("start"), systemImage: "house") }.tag(0)
            page { SearchScreen(api: api) }.tabItem { Label(S("search"), systemImage: "magnifyingglass") }.tag(1)
            page { LibraryScreen(api: api, id: nil, name: S("library"), collection: nil, sort: .name) }
                .tabItem { Label(S("library"), systemImage: "square.grid.2x2") }.tag(2)
            page { SettingsScreen() }.tabItem { Label(S("settings"), systemImage: "gearshape") }.tag(3)
        }
        // Pod odtwarzaczem zakładki mają być nieosiągalne także dla VoiceOver.
        .accessibilityHidden(app.playing != nil)
        .toolbarBackground(Palette.night, for: .tabBar)
    }

    private func page<C: View>(@ViewBuilder _ content: () -> C) -> some View {
        NavigationStack {
            content().background(Palette.night.ignoresSafeArea())
                .navigationDestination(for: Place.self) { place in
                    Group {
                        switch place {
                        case let .detail(id): DetailScreen(api: api, id: id)
                        case let .library(id, name, collection, sort): LibraryScreen(api: api, id: id, name: name, collection: collection, sort: sort)
                        case .favorites: FavoritesScreen(api: api)
                        }
                    }.background(Palette.night.ignoresSafeArea())
                }
        }
    }
}
