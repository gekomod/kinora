import SwiftUI

private struct Shelf: Identifiable { let id: String; let title: String; let items: [Item]; let more: Place? }
private struct HomeData { var views, featured, resume: [Item]; var shelves: [Shelf] }

struct HomeScreen: View {
    let api: Jellyfin
    @EnvironmentObject private var app: AppState
    @State private var fresh: HomeData?

    var body: some View {
        Load(id: 0, load: load) { first in
            content(fresh ?? first)
                .refreshable { if let new = try? await load() { fresh = new } }
                // Po filmie odświeżamy „Kontynuuj oglądanie”; krótka chwila, żeby serwer zapisał pozycję.
                .task(id: app.played) {
                    guard app.played > 0 else { return }
                    try? await Task.sleep(nanoseconds: 700_000_000)
                    if let new = try? await load(featured: (fresh ?? first).featured) { fresh = new }
                }
        }.toolbar(.hidden, for: .navigationBar)
    }

    private func load() async throws -> HomeData { try await load(featured: nil) }

    private func load(featured old: [Item]?) async throws -> HomeData {
        let api = api
        let views = try await api.views().filter(\.isVideoLibrary)
        async let resume = api.resume()
        async let next = api.nextUp()
        async let recent = api.latest(nil)
        async let featured = pick(old)
        let latest = try await withThrowingTaskGroup(of: (Int, [Item]).self) { group in
            for (i, v) in views.enumerated() { group.addTask { (i, try await api.latest(v.id)) } }
            var all = Array(repeating: [Item](), count: views.count)
            for try await (i, items) in group { all[i] = items }
            return all
        }
        var shelves = [Shelf(id: "next", title: S("next_up"), items: try await next, more: nil),
                       Shelf(id: "recent", title: S("recently_added"), items: try await recent, more: .library(id: nil, name: S("library"), collection: nil, sort: .added))]
        shelves += zip(views, latest).map { v, items in
            Shelf(id: v.id, title: S("latest", v.name), items: items, more: .library(id: v.id, name: v.name, collection: v.collectionType, sort: .added))
        }
        return HomeData(views: views, featured: try await featured, resume: try await resume, shelves: shelves.filter { !$0.items.isEmpty })
    }

    private func pick(_ old: [Item]?) async throws -> [Item] { if let old { return old }; return try await api.featured() }

    private func content(_ data: HomeData) -> some View {
        GeometryReader { box in
            let wide = box.size.width > 600
            ScrollView {
                VStack(alignment: .leading, spacing: 22) {
                    ZStack(alignment: .top) {
                        if data.featured.isEmpty { Color.clear.frame(height: 110) } else {
                            Banner(api: api, items: data.featured, width: box.size.width).frame(height: min(max(box.size.height * 0.62, 320), 620))
                        }
                        header
                    }
                    ScrollView(.horizontal, showsIndicators: false) {
                        HStack(spacing: 10) {
                            ForEach(data.views) { v in
                                category(v.name, ["movies": "film", "tvshows": "tv"][v.collectionType ?? ""] ?? "folder",
                                         .library(id: v.id, name: v.name, collection: v.collectionType, sort: .name))
                            }
                            category(S("my_list"), "star", .favorites)
                        }.padding(.horizontal, 16)
                    }
                    if !data.resume.isEmpty {
                        SectionTitle(S("resume"))
                        row { ForEach(data.resume) { i in ResumeCard(api: api, item: i, width: min(box.size.width - 60, 360)) { app.play(i.id) } } }
                    }
                    ForEach(data.shelves) { shelf in
                        SectionTitle(shelf.title, more: shelf.more)
                        row {
                            ForEach(shelf.items) { i in
                                NavigationLink(value: Place.detail(i.id)) { Tile(api: api, item: i).frame(width: wide ? 150 : 112) }.buttonStyle(.plain)
                            }
                        }
                    }
                }.padding(.bottom, 24)
            }.ignoresSafeArea(edges: .top).accessibilityIdentifier("home")
        }
    }

    private var header: some View {
        HStack(spacing: 10) {
            LogoMark().frame(width: 34)
            Text("KINORA").font(.title3.bold()).kerning(2)
            Spacer()
            Button(action: app.leave) {
                ZStack {
                    Circle().fill(Palette.brush)
                    Text(app.profile?.userName.prefix(1).uppercased() ?? "").bold()
                    Picture(url: app.profile.flatMap(api.avatar)).clipShape(Circle())
                }.frame(width: 42, height: 42)
            }.buttonStyle(.plain).accessibilityLabel(S("profile"))
        }.padding(.horizontal, 16).padding(.top, topInset + 8)
    }

    private var topInset: CGFloat {
        (UIApplication.shared.connectedScenes.first as? UIWindowScene)?.windows.first?.safeAreaInsets.top ?? 0
    }

    private func category(_ name: String, _ icon: String, _ place: Place) -> some View {
        NavigationLink(value: place) {
            VStack(spacing: 8) { Image(systemName: icon).font(.title2).foregroundColor(Palette.accentLight); Text(name).font(.caption).lineLimit(1) }
                .frame(width: 104, height: 78).background(RoundedRectangle(cornerRadius: 14).fill(Palette.panel.opacity(0.7)))
                .overlay(RoundedRectangle(cornerRadius: 14).stroke(Palette.line))
        }.buttonStyle(.plain)
    }

    private func row<C: View>(@ViewBuilder _ content: () -> C) -> some View {
        ScrollView(.horizontal, showsIndicators: false) { LazyHStack(alignment: .top, spacing: 10, content: content).padding(.horizontal, 16) }.padding(.top, -10)
    }
}

struct SectionTitle: View {
    let title: String
    let more: Place?
    init(_ title: String, more: Place? = nil) { self.title = title; self.more = more }
    var body: some View {
        HStack {
            Text(title).font(.title3.bold()).lineLimit(1)
            Spacer()
            if let more { NavigationLink(value: more) { Text(S("see_more")).font(.footnote) }.foregroundColor(Palette.accentLight) }
        }.padding(.horizontal, 16)
    }
}

/// Przesuwany baner; sam zmienia pozycję co 6 s.
private struct Banner: View {
    let api: Jellyfin
    let items: [Item]
    let width: CGFloat
    @EnvironmentObject private var app: AppState
    @State private var page = 0

    var body: some View {
        TabView(selection: $page) { ForEach(Array(items.enumerated()), id: \.element.id) { i, item in slide(item).tag(i) } }
            .tabViewStyle(.page(indexDisplayMode: items.count > 1 ? .always : .never))
            .task(id: "\(page)|\(app.playing == nil)") {
                guard items.count > 1, app.playing == nil else { return }
                try? await Task.sleep(nanoseconds: 6_000_000_000)
                if !Task.isCancelled { withAnimation { page = (page + 1) % items.count } }
            }
    }

    private func slide(_ item: Item) -> some View {
        ZStack(alignment: .bottomLeading) {
            // Na wąskim ekranie plakat wypełnia baner lepiej niż szerokie tło.
            Picture(url: width < 600 ? api.poster(item) ?? api.backdrop(item) : api.backdrop(item))
            LinearGradient(stops: [.init(color: .black.opacity(0.45), location: 0), .init(color: .clear, location: 0.35),
                                   .init(color: Palette.night.opacity(0.75), location: 0.7), .init(color: Palette.night, location: 1)], startPoint: .top, endPoint: .bottom)
            VStack(alignment: .leading, spacing: 10) {
                TitleArt(url: api.logo(item), name: item.name, height: 90, font: .system(size: 32, weight: .black).italic())
                Text((item.genres.prefix(2) + [item.year.map(String.init), item.type == "Series" ? nil : item.runTimeTicks.map(formatDuration)].compactMap { $0 })
                    .joined(separator: "  •  ")).font(.footnote).foregroundColor(Palette.muted)
                HStack(spacing: 10) {
                    if item.isPlayable { PillButton(S("watch_now"), icon: "play.fill") { app.play(item.id) } }
                    NavigationLink(value: Place.detail(item.id)) {
                        Label(S("details"), systemImage: "info.circle").font(.subheadline.weight(.semibold)).padding(.horizontal, 18).frame(minHeight: 48)
                            .background(Capsule().fill(Palette.panel.opacity(0.7))).overlay(Capsule().stroke(Palette.line))
                    }.buttonStyle(.plain)
                }
            }.padding(.horizontal, 20).padding(.bottom, 48)
        }.frame(maxWidth: .infinity, maxHeight: .infinity).clipped()
    }
}

private struct ResumeCard: View {
    let api: Jellyfin
    let item: Item
    let width: CGFloat
    let action: () -> Void
    var body: some View {
        Button(action: action) {
            ZStack(alignment: .bottomLeading) {
                Palette.panel
                Picture(url: api.backdrop(item) ?? api.poster(item))
                LinearGradient(colors: [.clear, .black.opacity(0.85)], startPoint: .center, endPoint: .bottom)
                VStack(alignment: .leading, spacing: 8) {
                    HStack { Image(systemName: "play.circle.fill").font(.title2); Text(item.label(letter: episodeLetter)).font(.subheadline.bold()).lineLimit(2).multilineTextAlignment(.leading) }
                    ProgressLine(value: item.watched ?? 0)
                }.padding(12)
            }.frame(width: width, height: width * 0.5).clipShape(RoundedRectangle(cornerRadius: 14))
        }.buttonStyle(.plain).accessibilityIdentifier("resume-\(item.id)")
    }
}
