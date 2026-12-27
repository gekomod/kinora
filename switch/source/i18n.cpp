#include "i18n.h"
#include <map>

namespace {
std::string current = "en";
const std::map<std::string, std::pair<const char*, const char*>> TEXTS = {
    {"Serwer", {"Server", "Server"}},
    {"Język: {0}", {"Language: {0}", "Sprache: {0}"}},
    {"Nazwa użytkownika", {"Username", "Benutzername"}},
    {"Hasło", {"Password", "Passwort"}},
    {"Zaloguj się", {"Sign in", "Anmelden"}},
    {"Zaloguj kodem", {"Sign in with a code", "Mit Code anmelden"}},
    {"Wpisz ten kod w panelu serwera Kinora: Urządzenia → Szybkie logowanie. W Jellyfin: profil → Quick Connect.",
     {"Enter this code in the Kinora server panel: Urządzenia → Szybkie logowanie. In Jellyfin: profile → Quick Connect.",
      "Gib diesen Code im Kinora-Server-Panel ein: Urządzenia → Szybkie logowanie. In Jellyfin: Profil → Quick Connect."}},
    {"Logowanie kodem jest wyłączone na tym serwerze", {"Signing in with a code is turned off on this server", "Die Anmeldung mit Code ist auf diesem Server deaktiviert"}},
    {"Kod wygasł. Spróbuj jeszcze raz.", {"The code has expired. Try again.", "Der Code ist abgelaufen. Versuche es noch einmal."}},
    {"Wstecz", {"Back", "Zurück"}},
    {"Pauza", {"Pause", "Pause"}},
    {"Odtwarzaj", {"Play", "Wiedergabe"}},
    {"Wersja {0}", {"Version {0}", "Version {0}"}},
    {"Nowa wersja Kinory: {0}", {"New Kinora version: {0}", "Neue Kinora-Version: {0}"}},
    {"Pobierze się i uruchomi sama. Logowanie i ustawienia zostają.", {"It will download and start by itself. Your sign-in and settings stay.", "Sie wird geladen und startet von selbst. Anmeldung und Einstellungen bleiben."}},
    {"Zaktualizuj", {"Update", "Aktualisieren"}},
    {"Później", {"Later", "Später"}},
    {"Pobieranie: {0}%", {"Downloading: {0}%", "Wird geladen: {0}%"}},
    {"Nie udało się pobrać aktualizacji", {"Could not download the update", "Das Update konnte nicht geladen werden"}},
    {"Nie udało się sprawdzić aktualizacji", {"Could not check for updates", "Die Update-Suche ist fehlgeschlagen"}},
    {"Masz najnowszą wersję", {"You have the latest version", "Du hast die neueste Version"}},
    {"Zaktualizowano. Uruchom Kinorę ponownie.", {"Updated. Start Kinora again.", "Aktualisiert. Starte Kinora neu."}},
    {"Zamknij", {"Close", "Schließen"}},
    {"Anuluj", {"Cancel", "Abbrechen"}},
    {"Łączenie…", {"Connecting…", "Verbinden…"}},
    {"Błędna nazwa użytkownika lub hasło", {"Wrong username or password", "Benutzername oder Passwort falsch"}},
    {"Nie można połączyć z serwerem", {"Cannot connect to the server", "Keine Verbindung zum Server"}},
    {"Kontynuuj oglądanie", {"Continue watching", "Weiterschauen"}},
    {"Następne odcinki", {"Next up", "Nächste Folgen"}},
    {"Biblioteki", {"Libraries", "Bibliotheken"}},
    {"Ostatnio dodane", {"Recently added", "Neu hinzugefügt"}},
    {"Ustawienia", {"Settings", "Einstellungen"}},
    {"Sprawdź aktualizacje", {"Check for updates", "Nach Updates suchen"}},
    {"Wyloguj", {"Sign out", "Abmelden"}},
    {"Wygaszacz: {0}", {"Screensaver: {0}", "Schoner: {0}"}},
    {"Jasność: {0}", {"Brightness: {0}", "Helligkeit: {0}"}},
    {"z konsoli", {"console", "Konsole"}},
    {"wł.", {"on", "an"}},
    {"wył.", {"off", "aus"}},
    {"Oglądaj", {"Watch", "Ansehen"}},
    {"Wznów od {0}", {"Resume {0}", "Fortsetzen ab {0}"}},
    {"Od początku", {"From the beginning", "Von Anfang an"}},
    {"Sezon {0}", {"Season {0}", "Staffel {0}"}},
    {"Nic tu jeszcze nie ma", {"Nothing here yet", "Hier ist noch nichts"}},
    {"Spróbuj ponownie", {"Try again", "Erneut versuchen"}},
    {"Transkodowanie", {"Transcoding", "Transkodierung"}},
    {"Nie można odtworzyć tego pliku", {"Cannot play this file", "Diese Datei kann nicht abgespielt werden"}},
    {"Dźwięk: {0}", {"Audio: {0}", "Ton: {0}"}},
    {"Napisy: {0}", {"Subtitles: {0}", "Untertitel: {0}"}},
    {"Głośność: {0}%", {"Volume: {0}%", "Lautstärke: {0}%"}},
    {"wyłączone", {"off", "aus"}},
    {"A wybierz   X ustawienia   + wyjście", {"A select   X settings   + exit", "A wählen   X Einstellungen   + beenden"}},
    {"A wybierz   B wstecz   + wyjście", {"A select   B back   + exit", "A wählen   B zurück   + beenden"}},
    {"A pauza   ←→ 10 s   ↑↓ głośność   L/R 60 s   Y dźwięk   X napisy   B wstecz",
     {"A pause   ←→ 10 s   ↑↓ volume   L/R 60 s   Y audio   X subtitles   B back", "A Pause   ←→ 10 s   ↑↓ Lautstärke   L/R 60 s   Y Ton   X Untertitel   B zurück"}},
};
}

void i18n::setLanguage(const std::string& code) { current = code == "pl" || code == "de" ? code : "en"; }
const std::string& i18n::language() { return current; }
void i18n::next() { current = current == "pl" ? "en" : current == "en" ? "de" : "pl"; }
const char* i18n::name() { return current == "pl" ? "Polski" : current == "de" ? "Deutsch" : "English"; }

std::string T(const char* text, const std::string& value) {
    std::string out = text;
    if (current != "pl") {
        auto row = TEXTS.find(text);
        if (row != TEXTS.end()) out = current == "de" ? row->second.second : row->second.first;
    }
    auto at = out.find("{0}");
    if (at != std::string::npos) out.replace(at, 3, value);
    return out;
}
