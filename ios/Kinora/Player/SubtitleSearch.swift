import SwiftUI

/// Szukanie napisów przez serwer. Szuka od razu: w preferowanym języku napisów, a bez niego w języku aplikacji.
struct SubtitleSearch: View {
    let playback: Playback
    let onClose: () -> Void
    @State private var language = Settings.languages.contains(Settings.subtitles) ? Settings.subtitles : currentLanguage
    @State private var found: [RemoteSubtitle]?
    @State private var problem: String?
    @State private var downloading = false

    var body: some View {
        SheetFrame(title: S("subs_search"), onClose: onClose) {
            VStack(spacing: 12) {
                Picker("", selection: $language) { ForEach(Settings.languages, id: \.self) { Text(S("subs_\($0)")).tag($0) } }
                    .pickerStyle(.segmented).disabled(downloading).padding(.horizontal)
                if let problem { Text(problem).multilineTextAlignment(.center).padding(.horizontal) }
                if downloading { Text(S("subs_loading")) }
                if downloading || (found == nil && problem == nil) { ProgressView().tint(.white) }
                if let found, !downloading {
                    if found.isEmpty && problem == nil { Text(S("subs_none")).multilineTextAlignment(.center).padding(.horizontal) }
                    List(found) { s in
                        Button { pick(s) } label: {
                            VStack(alignment: .leading, spacing: 3) {
                                Text(s.name).font(.subheadline.weight(.semibold)).foregroundColor(.white).lineLimit(2)
                                let details = [s.matchesFile ? S("subs_match") : nil, s.downloads.map { S("subs_downloads", $0.formatted()) }].compactMap { $0 }
                                if !details.isEmpty { Text(details.joined(separator: "  •  ")).font(.caption).foregroundColor(Palette.muted) }
                            }
                        }.listRowBackground(Palette.panel)
                    }.scrollContentBackground(.hidden)
                } else { Spacer() }
            }.foregroundColor(.white)
        }
        .task(id: language) {
            found = nil
            problem = nil
            do { found = try await playback.api.findSubtitles(playback.item.id, language: language) } catch {
                if !Task.isCancelled { problem = message(error) }
            }
        }
    }

    private func message(_ error: Error) -> String { S((error as? HttpError)?.code == 403 ? "subs_denied" : "error_network") }

    private func pick(_ s: RemoteSubtitle) {
        guard !downloading else { return }
        downloading = true
        problem = nil
        // Zwykłe zadanie, nie .task: zamknięcie okna nie przerywa pobierania.
        Task {
            do { if try await playback.download(s) { onClose() } else { problem = S("subs_missing") } } catch { problem = message(error) }
            downloading = false
        }
    }
}
