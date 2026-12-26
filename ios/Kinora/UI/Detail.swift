import SwiftUI

private struct Title { let item: Item; let seasons: [Item]; let next: Item? }

struct DetailScreen: View {
    let api: Jellyfin
    let id: String
    @EnvironmentObject private var app: AppState

    var body: some View {
        // Po filmie wczytujemy od nowa, żeby „Wznów od…” było aktualne.
        Load(id: id, load: load) { Card(api: api, title: $0, reload: load) }
            .toolbarBackground(.hidden, for: .navigationBar).navigationBarTitleDisplayMode(.inline)
    }

    private func load() async throws -> Title {
        let item = try await api.item(id)
        guard item.type == "Series" else { return Title(item: item, seasons: [], next: nil) }
        async let seasons = api.seasons(id)
        async let next = api.nextEpisode(id)
        return Title(item: item, seasons: try await seasons, next: try await next)
    }
}

private struct Card: View {
    let api: Jellyfin
    @State var title: Title
    let reload: () async throws -> Title
    @EnvironmentObject private var app: AppState
    @Environment(\.openURL) private var openURL
    @State private var favorite = false
    @State private var seasonId: String?
    @State private var episodes: [Item]?
    @State private var failed = false
    @State private var attempt = 0
    private struct Episodes: Equatable { let season: String?; let played, attempt: Int }

    private var item: Item { title.item }
    private var series: Bool { item.type == "Series" }
    private var current: Item? {
        guard let episodes else { return nil }
        return episodes.first { $0.id == title.next?.id } ?? episodes.first { $0.userData?.played != true } ?? episodes.first
    }

    var body: some View {
        GeometryReader { box in
            ScrollView {
                VStack(alignment: .leading, spacing: 16) {
                    header(box.size)
                    VStack(alignment: .leading, spacing: 16) {
                        facts
                        actions
                        if let text = item.overview, !text.isEmpty { Text(text).font(.subheadline).lineSpacing(4).foregroundColor(.white.opacity(0.88)) }
                        if series && !title.seasons.isEmpty { seasonList }
                    }.padding(.horizontal, 16).frame(maxWidth: 900, alignment: .leading)
                    if !item.people.isEmpty { cast }
                    Similar(api: api, id: item.id)
                }.padding(.bottom, 30)
            }.ignoresSafeArea(edges: .top).accessibilityIdentifier("detail")
        }
        .onAppear {
            favorite = item.userData?.favorite == true
            if seasonId == nil { seasonId = title.next?.seasonId ?? title.seasons.first?.id }
        }
        .task(id: app.played) {
            guard app.played > 0 else { return }
            try? await Task.sleep(nanoseconds: 700_000_000)
            if let new = try? await reload() { title = new }
        }
        .task(id: Episodes(season: seasonId, played: app.played, attempt: attempt)) {
            guard let seasonId else { return }
            failed = false
            do { episodes = try await api.episodes(item.id, season: seasonId) } catch { if !Task.isCancelled { failed = episodes == nil } }
        }
    }

    private func header(_ size: CGSize) -> some View {
        ZStack(alignment: .bottomLeading) {
            Picture(url: api.backdrop(item) ?? api.poster(item))
            LinearGradient(stops: [.init(color: .black.opacity(0.45), location: 0), .init(color: .clear, location: 0.35), .init(color: .clear, location: 0.6),
                                   .init(color: Palette.night, location: 1)], startPoint: .top, endPoint: .bottom)
            VStack(alignment: .leading, spacing: 8) {
                Text(S(series ? "kind_series" : item.type == "Episode" ? "kind_episode" : "kind_movie")).font(.caption2.bold())
                    .padding(.horizontal, 14).padding(.vertical, 4).background(Capsule().fill(Palette.brush))
                TitleArt(url: api.logo(item), name: item.name, height: 100, font: .system(size: 32, weight: .black))
                if item.type == "Episode" { Text(item.label(letter: episodeLetter)).font(.subheadline).foregroundColor(Palette.muted) }
            }.padding(.horizontal, 16)
        }.frame(height: min(max(size.height * (size.width > size.height ? 0.7 : 0.48), 280), 560)).clipped()
    }

    private var facts: some View {
        let quality = (series ? current : item)?.badges ?? []
        let text = [item.year.map(String.init), series ? S("season_count", title.seasons.count) : item.runTimeTicks.map(formatDuration)].compactMap { $0 } + item.genres.prefix(2)
        return VStack(alignment: .leading, spacing: 10) {
            Text(text.joined(separator: "  •  ")).font(.footnote)
            HStack(spacing: 8) {
                if let rating = item.rating {
                    Label(rating.formatted(.number.precision(.fractionLength(1))), systemImage: "star.fill").font(.footnote.bold()).foregroundColor(Palette.gold)
                }
                if let age = ageLabel(item.officialRating) { badge(age, .white) }
                ForEach(quality, id: \.self) { badge($0, $0.contains("UHD") ? Palette.gold : Palette.accentLight) }
            }
        }
    }

    private func badge(_ text: String, _ color: Color) -> some View {
        Text(text).font(.caption2.bold()).foregroundColor(color).padding(.horizontal, 8).padding(.vertical, 3).overlay(RoundedRectangle(cornerRadius: 7).stroke(color))
    }

    private var actions: some View {
        let target = series ? title.next ?? current : item.isPlayable ? item : nil
        return VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 10) {
                if let target {
                    PillButton(target.resumeTicks > 0 ? S("resume_from", formatTime(target.resumeTicks / ticksPerSecond)) : S("watch_now"), icon: "play.fill") { app.play(target.id) }
                        .accessibilityIdentifier("play")
                }
                PillButton(S("my_list"), icon: favorite ? "checkmark" : "plus", primary: false, action: toggleFavorite)
            }
            HStack(spacing: 10) {
                if !series, item.resumeTicks > 0 { PillButton(S("from_start"), primary: false) { app.play(item.id, fromStart: true) } }
                if let trailer = item.trailers.compactMap({ URL(string: $0.url) }).first(where: { $0.scheme == "https" || $0.scheme == "http" }) {
                    PillButton(S("trailer"), icon: "play.rectangle", primary: false) { openURL(trailer) }
                }
            }
        }
    }

    private func toggleFavorite() {
        favorite.toggle()
        let wanted = favorite
        Task { do { try await api.setFavorite(item.id, wanted) } catch { favorite = !wanted } }
    }

    private var seasonList: some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack {
                Menu {
                    ForEach(title.seasons) { s in Button(s.name) { if seasonId != s.id { episodes = nil; seasonId = s.id } } }
                } label: {
                    Label(title.seasons.first { $0.id == seasonId }?.name ?? S("season"), systemImage: "chevron.down").font(.subheadline.bold())
                        .padding(.horizontal, 18).frame(height: 44).background(Capsule().fill(Palette.brush))
                }
                Spacer()
                if let episodes { Text(S("episode_count", episodes.count)).font(.footnote).foregroundColor(Palette.muted) }
            }
            if let episodes { ForEach(episodes) { e in EpisodeRow(api: api, episode: e, highlighted: e.id == current?.id).id(e.id + "\(e.userData?.played == true)") } }
            else if failed { PillButton(S("retry")) { attempt += 1 } }
            else { ProgressView().tint(Palette.accent).frame(maxWidth: .infinity, minHeight: 100) }
        }
    }

    private var cast: some View {
        VStack(alignment: .leading, spacing: 12) {
            SectionTitle(S("cast"))
            ScrollView(.horizontal, showsIndicators: false) {
                LazyHStack(alignment: .top, spacing: 14) {
                    ForEach(Array(item.people.prefix(20).enumerated()), id: \.offset) { _, p in
                        VStack(spacing: 5) {
                            ZStack { Circle().fill(Palette.panel); Text(p.name.prefix(1)).font(.title); Picture(url: p.imageTag == nil ? nil : api.image(p.id, "Primary", width: 200)).clipShape(Circle()) }
                                .frame(width: 80, height: 80)
                            Text(p.name).font(.caption).lineLimit(2)
                            Text(p.role ?? "").font(.caption2).foregroundColor(Palette.muted).lineLimit(1)
                        }.multilineTextAlignment(.center).frame(width: 90)
                    }
                }.padding(.horizontal, 16)
            }
        }
    }
}

/// Wiersz odcinka; ten do obejrzenia ma opis i jaśniejszą ramkę.
private struct EpisodeRow: View {
    let api: Jellyfin
    let episode: Item
    let highlighted: Bool
    @EnvironmentObject private var app: AppState
    @State private var played: Bool

    init(api: Jellyfin, episode: Item, highlighted: Bool) {
        self.api = api; self.episode = episode; self.highlighted = highlighted
        _played = State(initialValue: episode.userData?.played == true)
    }

    var body: some View {
        HStack(spacing: 12) {
            Button { app.play(episode.id) } label: {
                HStack(spacing: 12) {
                    ZStack(alignment: .bottom) {
                        Palette.panel
                        Picture(url: api.poster(episode))
                        if let watched = episode.watched { ProgressLine(value: watched).padding(6) }
                    }.frame(width: highlighted ? 140 : 112, height: highlighted ? 84 : 63).clipShape(RoundedRectangle(cornerRadius: 10))
                    VStack(alignment: .leading, spacing: 4) {
                        Text([episode.episode.map { "\($0)." }, episode.name].compactMap { $0 }.joined(separator: " ")).font(.subheadline.weight(.semibold)).lineLimit(2)
                        HStack(spacing: 6) {
                            if let run = episode.runTimeTicks { Text(formatDuration(run)).font(.caption).foregroundColor(Palette.muted) }
                            if played { Image(systemName: "checkmark").font(.caption.bold()).foregroundColor(Palette.accentLight).accessibilityLabel(S("watched")) }
                        }
                        if highlighted, let text = episode.overview { Text(text).font(.caption).foregroundColor(Palette.muted).lineLimit(3) }
                    }.multilineTextAlignment(.leading)
                    Spacer(minLength: 0)
                }.contentShape(Rectangle())
            }.buttonStyle(.plain).accessibilityIdentifier("episode-\(episode.id)")
            Menu {
                Button(S("from_start")) { app.play(episode.id, fromStart: true) }
                Button(S(played ? "mark_unwatched" : "mark_watched")) {
                    played.toggle()
                    let wanted = played
                    Task { do { try await api.setPlayed(episode.id, wanted) } catch { played = !wanted } }
                }
            } label: { Image(systemName: "ellipsis").frame(width: 40, height: 44).contentShape(Rectangle()) }.accessibilityLabel(S("options"))
        }
        .padding(8).background(RoundedRectangle(cornerRadius: 14).fill(Palette.panel.opacity(highlighted ? 1 : 0.5)))
        .overlay(RoundedRectangle(cornerRadius: 14).stroke(highlighted ? Palette.accentLight : Palette.line))
    }
}

/// „Podobne” to dodatek: gdy serwer go nie da, po prostu go nie ma.
private struct Similar: View {
    let api: Jellyfin
    let id: String
    @State private var items: [Item] = []
    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            if !items.isEmpty {
                SectionTitle(S("similar"))
                ScrollView(.horizontal, showsIndicators: false) {
                    LazyHStack(spacing: 10) {
                        ForEach(items) { i in NavigationLink(value: Place.detail(i.id)) { Tile(api: api, item: i).frame(width: 112) }.buttonStyle(.plain) }
                    }.padding(.horizontal, 16)
                }
            }
        }.task { if items.isEmpty { items = (try? await api.similar(id)) ?? [] } }
    }
}
