import SwiftUI

private let columns = [GridItem(.adaptive(minimum: 104, maximum: 170), spacing: 12)]

struct Poster: View {
    let api: Jellyfin
    let item: Item
    var body: some View {
        let place: Place = item.isFolder ? .library(id: item.id, name: item.name, collection: item.collectionType, sort: .name) : .detail(item.id)
        NavigationLink(value: place) {
            VStack(spacing: 6) {
                Tile(api: api, item: item)
                Text(item.type == "Episode" ? item.label(letter: episodeLetter) : item.name).font(.caption).lineLimit(2, reservesSpace: true).multilineTextAlignment(.center)
                    .accessibilityHidden(true)  // nazwę podaje już okładka
            }
        }.buttonStyle(.plain)
    }
}

/// Biblioteka wczytywana po 60 pozycji.
struct LibraryScreen: View {
    let api: Jellyfin
    let id: String?
    let name: String
    let collection: String?
    @State var sort: Sort
    @EnvironmentObject private var app: AppState
    @State private var filter = Filter.all
    @State private var items: [Item] = []
    @State private var total: Int?
    @State private var failed = false
    @State private var loading = false
    @State private var attempt = 0
    @State private var shown: Query?
    private struct Query: Equatable { let sort: Sort; let filter: Filter; let attempt: Int }
    private var query: Query { Query(sort: sort, filter: filter, attempt: attempt) }

    var body: some View {
        ScrollView {
            Picker("", selection: $filter) { ForEach(Filter.allCases, id: \.self) { Text(S($0.rawValue)).tag($0) } }.pickerStyle(.segmented).padding(.horizontal, 16)
            if let total, total > 0 { Text("\(total) \(S("titles"))").font(.footnote).foregroundColor(Palette.muted).padding(.top, 6) }
            LazyVGrid(columns: columns, spacing: 16) {
                ForEach(items) { i in Poster(api: api, item: i).onAppear { if i.id == items.last?.id { Task { await more() } } } }
            }.padding(16)
            if failed { VStack(spacing: 12) { Text(S("error_network")); PillButton(S("retry")) { if items.isEmpty { attempt += 1 } else { Task { await more() } } } } }
            else if total == nil || loading { ProgressView().tint(Palette.accent).padding(40) }
            else if items.isEmpty { Text(S("empty")).foregroundColor(Palette.muted).padding(40) }
        }
        .navigationTitle(name).navigationBarTitleDisplayMode(.inline)
        .toolbar {
            Menu { Picker("", selection: $sort) { ForEach(Sort.allCases, id: \.self) { Text(S("sort_\($0.rawValue)")).tag($0) } } } label: { Image(systemName: "arrow.up.arrow.down") }
                .accessibilityLabel(S("sort", S("sort_\(sort.rawValue)")))
        }
        // Powrót ze szczegółów nie może wyczyścić listy, dlatego pamiętamy, co jest pokazane.
        .task(id: query) { if shown != query { await first() } }
    }

    private func first() async {
        let wanted = query
        failed = false; total = nil; items = []
        do {
            let page = try await api.browse(parent: id, collection: collection, start: 0, sort: sort, filter: filter)
            guard !Task.isCancelled else { return }
            items = page.items; total = page.total; shown = wanted
        } catch { problem(error) }
    }

    private func more() async {
        guard !loading, let total, items.count < total else { return }
        let wanted = query
        loading = true
        failed = false
        defer { loading = false }
        do {
            let page = try await api.browse(parent: id, collection: collection, start: items.count, sort: sort, filter: filter)
            guard wanted == query, shown == wanted else { return }
            let known = Set(items.map(\.id)), new = page.items.filter { !known.contains($0.id) }
            items += new
            if new.isEmpty { self.total = items.count }
        } catch { problem(error) }
    }

    private func problem(_ error: Error) {
        guard !Task.isCancelled else { return }
        if (error as? HttpError)?.code == 401 { app.expired() } else { failed = true }
    }
}

struct FavoritesScreen: View {
    let api: Jellyfin
    var body: some View {
        Load(id: 0, load: { try await api.favorites() }) { items in
            if items.isEmpty { Text(S("empty")).foregroundColor(Palette.muted) } else {
                ScrollView { LazyVGrid(columns: columns, spacing: 16) { ForEach(items) { Poster(api: api, item: $0) } }.padding(16) }
            }
        }.navigationTitle(S("my_list")).navigationBarTitleDisplayMode(.inline)
    }
}

struct SearchScreen: View {
    let api: Jellyfin
    @EnvironmentObject private var app: AppState
    @State private var term = ""
    @State private var found: [Item]?
    @State private var failed = false

    var body: some View {
        ScrollView {
            if failed { Text(S("error_network")).padding(40) }
            else if let found {
                if found.isEmpty { Text(S("empty")).foregroundColor(Palette.muted).padding(40) }
                LazyVGrid(columns: columns, spacing: 16) { ForEach(found) { Poster(api: api, item: $0) } }.padding(16)
            }
        }
        .frame(maxWidth: .infinity)
        .navigationTitle(S("search"))
        .searchable(text: $term, placement: .navigationBarDrawer(displayMode: .always), prompt: S("search_library")).autocorrectionDisabled()
        .task(id: term) {
            let text = term.trimmingCharacters(in: .whitespaces)
            failed = false
            guard !text.isEmpty else { found = nil; return }
            // Krótka zwłoka, żeby nie pytać serwera po każdej literze.
            try? await Task.sleep(nanoseconds: 350_000_000)
            guard !Task.isCancelled else { return }
            do { found = try await api.search(text) } catch {
                guard !Task.isCancelled else { return }
                if (error as? HttpError)?.code == 401 { app.expired() } else { failed = true }
            }
        }
    }
}
