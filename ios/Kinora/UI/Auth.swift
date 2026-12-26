import SwiftUI

struct ProfilesScreen: View {
    @EnvironmentObject private var app: AppState
    @State private var managing = false

    var body: some View {
        ScrollView {
            VStack(spacing: 28) {
                LogoMark().frame(width: 72).padding(.top, 60)
                Text(S("who_watches")).font(.largeTitle.bold())
                LazyVGrid(columns: [GridItem(.adaptive(minimum: 120, maximum: 150), spacing: 20)], spacing: 24) {
                    ForEach(app.profiles) { p in
                        Button { if managing { app.remove(p) } else { app.enter(p) } } label: { face(p) }.buttonStyle(.plain)
                            .accessibilityLabel(managing ? "\(S("remove")) \(p.userName)" : p.userName)
                    }
                    Button { app.entry = .login(server: app.profiles.last?.server ?? "", name: "") } label: {
                        VStack(spacing: 10) {
                            Image(systemName: "plus").font(.largeTitle).frame(width: 104, height: 104).background(Circle().fill(Palette.panel)).overlay(Circle().stroke(Palette.line))
                            Text(S("add_profile"))
                        }
                    }.buttonStyle(.plain)
                }.frame(maxWidth: 640)
                PillButton(S(managing ? "done" : "manage"), primary: false) { managing.toggle() }
            }.padding(24).frame(maxWidth: .infinity)
        }
    }

    private func face(_ p: Profile) -> some View {
        VStack(spacing: 10) {
            ZStack {
                Circle().fill(Palette.brush)
                Text(p.userName.prefix(1).uppercased()).font(.largeTitle.bold())
                Picture(url: app.store.client(p).avatar(p)).clipShape(Circle())
                if managing { Circle().fill(.black.opacity(0.6)); Image(systemName: "trash").font(.title) }
            }.frame(width: 104, height: 104)
            Text(p.userName).lineLimit(1)
            Text(URL(string: p.server)?.host ?? p.server).font(.caption2).foregroundColor(Palette.muted).lineLimit(1)
        }
    }
}

/// Najpierw adres, potem konto: hasłem albo kodem.
struct LoginScreen: View {
    @EnvironmentObject private var app: AppState
    @State var server: String
    @State var name: String
    @State private var found: String?
    @State private var password = ""
    @State private var remember = true
    @State private var problem: String?
    @State private var code: QuickConnect?
    @State private var busy: Task<Void, Never>?
    @FocusState private var focus: Field?
    private enum Field { case server, name, password }

    var body: some View {
        ScrollView {
            VStack(spacing: 18) {
                LogoMark().frame(width: 84).padding(.top, 48)
                Text(S(found == nil ? "connect_title" : "login_title")).font(.title.bold()).multilineTextAlignment(.center)
                Text(found ?? S("connect_hint")).foregroundColor(Palette.muted).multilineTextAlignment(.center)
                if found == nil { address } else if let code { waiting(code) } else { account }
                if let problem { Text(problem).foregroundColor(.orange).multilineTextAlignment(.center).accessibilityIdentifier("problem") }
                if busy != nil && code == nil { ProgressView().tint(.white) }
                if !app.profiles.isEmpty { Button(S("cancel")) { stop(); app.entry = .profiles } }
            }.padding(24).frame(maxWidth: 480).frame(maxWidth: .infinity)
        }
        .scrollDismissesKeyboard(.interactively)
        .onDisappear(perform: stop)
        .onAppear { if !server.isEmpty && !name.isEmpty { connect() } }
    }

    private var address: some View {
        Group {
            field(S("server"), "network") {
                TextField("", text: $server, prompt: prompt(S("server"))).keyboardType(.URL).textContentType(.URL).focused($focus, equals: .server)
                    .submitLabel(.next).onSubmit(connect).accessibilityIdentifier("server")
            }
            PillButton(S("next"), action: connect).disabled(busy != nil).accessibilityIdentifier("next")
        }
    }

    private var account: some View {
        Group {
            field(S("username"), "person") {
                TextField("", text: $name, prompt: prompt(S("username"))).textContentType(.username).focused($focus, equals: .name)
                    .submitLabel(.next).onSubmit { focus = .password }.accessibilityIdentifier("username")
            }
            field(S("password"), "lock") {
                SecureField("", text: $password, prompt: prompt(S("password"))).textContentType(.password).focused($focus, equals: .password)
                    .submitLabel(.go).onSubmit(signIn).accessibilityIdentifier("password")
            }
            Toggle(S("remember_me"), isOn: $remember).tint(Palette.accent)
            if let found, found.hasPrefix("http://"), let host = URL(string: found)?.host, !isLocal(host) {
                Text(S("insecure")).font(.footnote).foregroundColor(.orange).multilineTextAlignment(.center)
            }
            PillButton(S("sign_in"), action: signIn).disabled(busy != nil).accessibilityIdentifier("signIn")
            PillButton(S("quick_connect"), icon: "number", primary: false, action: quick).disabled(busy != nil).accessibilityIdentifier("quick")
            Button(S("back")) { stop(); problem = nil; found = nil }
        }
    }

    private func waiting(_ q: QuickConnect) -> some View {
        Group {
            Text(q.code).font(.system(size: 56, weight: .bold, design: .rounded)).kerning(6).accessibilityIdentifier("code")
            Text(S("quick_connect_hint")).foregroundColor(Palette.muted).multilineTextAlignment(.center)
            ProgressView().tint(.white)
            PillButton(S("cancel"), primary: false, action: stop)
        }
    }

    private func prompt(_ text: String) -> Text { Text(text).foregroundColor(Palette.muted) }

    private func field<C: View>(_ label: String, _ icon: String, @ViewBuilder _ content: () -> C) -> some View {
        HStack(spacing: 12) { Image(systemName: icon).foregroundColor(Palette.accentLight).frame(width: 22); content().accessibilityLabel(label) }
            .autocorrectionDisabled().textInputAutocapitalization(.never).padding(.horizontal, 16).frame(height: 54)
            .background(RoundedRectangle(cornerRadius: 14).fill(Palette.panel)).overlay(RoundedRectangle(cornerRadius: 14).stroke(Palette.line))
    }

    private func stop() { busy?.cancel(); busy = nil; code = nil }

    private func run(_ work: @escaping () async throws -> Void, _ failed: @escaping (Error) -> String) {
        guard busy == nil else { return }
        problem = nil
        busy = Task {
            do { try await work() } catch { if !Task.isCancelled { problem = failed(error) } }
            if !Task.isCancelled { busy = nil; code = nil }
        }
    }

    private func connect() {
        guard !server.trimmingCharacters(in: .whitespaces).isEmpty else { return }
        run({
            if let address = try await findServer(server, device: app.store.device("")) { found = address; focus = name.isEmpty ? .name : .password } else {
                problem = S("error_network") + "\n" + S("local_network")
            }
        }, { _ in S("error_network") })
    }

    private func client(_ user: String) -> Jellyfin { Jellyfin(server: found ?? "", device: app.store.device(user)) }

    private func signIn() {
        let user = name.trimmingCharacters(in: .whitespaces)
        guard !user.isEmpty else { return }
        run({ app.signedIn(try await client(user).login(user, password), remember: remember) },
            { S(($0 as? HttpError)?.code == 401 ? "error_auth" : "error_network") })
    }

    private func quick() {
        // Własne id urządzenia: serwer nie może przy tym wylogować innego profilu z tego telefonu.
        let api = client("kod-" + UUID().uuidString)
        run({
            let q: QuickConnect
            do { q = try await api.quickStart() } catch is HttpError { problem = S("quick_off"); return }
            code = q
            while true {
                try await Task.sleep(nanoseconds: 2_500_000_000)
                do {
                    if let p = try await api.quickPoll(q.secret) { return app.signedIn(p, remember: remember) }
                } catch is URLError { try Task.checkCancellation() }  // chwilowy brak sieci nie przerywa czekania
            }
        }, { S($0 is HttpError ? "quick_expired" : "error_network") })
    }
}
