import SwiftUI

struct SettingsScreen: View {
    @EnvironmentObject private var app: AppState
    @AppStorage("language") private var language = ""
    @AppStorage("audio") private var audio = ""
    @AppStorage("subtitles") private var subtitles = ""
    @AppStorage("autoplay") private var autoplay = true
    @AppStorage("fill") private var fill = false

    var body: some View {
        Form {
            Section(S("set_account")) {
                if let p = app.profile { LabeledContent(p.userName, value: URL(string: p.server)?.host ?? p.server) }
                Button(S("who_watches"), action: app.leave)
            }.listRowBackground(Palette.panel)
            Section(S("set_playback")) {
                choice("audio_language", $audio, [("", "lang_default")])
                choice("subtitle_language", $subtitles, [("", "lang_default"), ("no", "subs_off")])
                Toggle(S("autoplay"), isOn: $autoplay).tint(Palette.accent)
                Toggle(S("fill_screen"), isOn: $fill).tint(Palette.accent)
            }.listRowBackground(Palette.panel)
            Section(S("set_language")) { choice("set_language", $language, [("", "lang_system")]) }.listRowBackground(Palette.panel)
            Section(S("set_about")) {
                Text(S("version", appVersion))
                Link(S("releases"), destination: URL(string: "https://github.com/gekomod/kinora/releases/latest")!)
            }.listRowBackground(Palette.panel)
        }
        .scrollContentBackground(.hidden).navigationTitle(S("settings")).navigationBarTitleDisplayMode(.inline)
    }

    private func choice(_ label: String, _ value: Binding<String>, _ first: [(String, String)]) -> some View {
        Picker(S(label), selection: value) {
            ForEach(first + Settings.languages.map { ($0, "lang_\($0)") }, id: \.0) { Text(S($0.1)).tag($0.0) }
        }
    }
}
