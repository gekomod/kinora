using System.Globalization;

namespace Kinora.App;

/// <summary>Teksty aplikacji: polski i angielski.</summary>
static class S
{
    public static readonly Dictionary<string, (string Pl, string En)> All = new()
    {
        ["start"] = ("Start", "Home"), ["discover"] = ("Odkrywaj", "Discover"), ["library"] = ("Biblioteka", "Library"), ["mylist"] = ("Moja lista", "My list"),
        ["downloads"] = ("Pobrane", "Downloads"), ["settings"] = ("Ustawienia", "Settings"), ["livetv"] = ("TV na żywo", "Live TV"),
        ["search"] = ("Szukaj filmów, seriali, aktorów...", "Search movies, series, actors..."), ["searchlib"] = ("Szukaj w bibliotece…", "Search this library…"),
        ["premiere"] = ("PREMIERA", "NEW RELEASE"), ["new"] = ("NOWOŚĆ", "NEW"), ["watch"] = ("Oglądaj teraz", "Watch now"), ["trailer"] = ("Zwiastun", "Trailer"),
        ["continue"] = ("Kontynuuj oglądanie", "Continue watching"), ["latest"] = ("Ostatnio dodane", "Recently added"), ["seeall"] = ("Zobacz wszystko", "See all"), ["seeall2"] = ("Zobacz wszystko", "See all"),
        ["nextup"] = ("Następne odcinki", "Next up"), ["foryou"] = ("Polecane dla Ciebie", "Recommended for you"), ["random"] = ("Może to?", "How about these?"),
        ["appearance"] = ("Wygląd", "Appearance"), ["color"] = ("Kolor aplikacji", "App color"), ["violet"] = ("Fioletowy", "Violet"), ["blue"] = ("Niebieski", "Blue"), ["teal"] = ("Turkusowy", "Teal"), ["green"] = ("Zielony", "Green"), ["orange"] = ("Pomarańczowy", "Orange"), ["red"] = ("Czerwony", "Red"), ["pink"] = ("Różowy", "Pink"),
        ["homepage"] = ("Strona główna", "Home page"), ["homehint"] = ("Wybierz sekcje i ich kolejność. Każdy profil ma własną stronę główną.", "Choose sections and their order. Each profile has its own home page."), ["customize"] = ("Dostosuj stronę główną", "Customize home page"), ["homereset"] = ("Przywróć domyślną", "Restore default"),
        ["homehero"] = ("Baner z polecanymi tytułami", "Featured banner"), ["hometiles"] = ("Kafelki bibliotek", "Library tiles"), ["homeempty"] = ("Wszystkie sekcje są ukryte", "All sections are hidden"), ["moveup"] = ("Przesuń wyżej", "Move up"), ["movedown"] = ("Przesuń niżej", "Move down"),
        ["who"] = ("Kto ogląda?", "Who's watching?"), ["add"] = ("Dodaj", "Add"), ["manage"] = ("Zarządzaj profilami", "Manage profiles"), ["done"] = ("Gotowe", "Done"),
        ["connect"] = ("Połącz z serwerem", "Connect to server"), ["connecthint"] = ("Wpisz sam adres, bez http i https", "Just the address, no http or https"),
        ["server"] = ("np. 192.168.1.10 lub filmy.mojadomena.pl", "e.g. 192.168.1.10 or movies.mydomain.com"), ["next"] = ("Dalej", "Next"), ["back"] = ("Wstecz", "Back"),
        ["login"] = ("Zaloguj się do KINORA", "Sign in to KINORA"), ["loginhint"] = ("Twoje filmy i seriale w oryginalnej jakości", "Your movies and series in original quality"),
        ["username"] = ("Nazwa użytkownika", "Username"), ["password"] = ("Hasło", "Password"), ["signin"] = ("Zaloguj się", "Sign in"), ["remember"] = ("Zapamiętaj mnie", "Remember me"),
        ["quick"] = ("Zaloguj kodem (Quick Connect)", "Sign in with a code (Quick Connect)"), ["quickhint"] = ("Wpisz ten kod w panelu serwera Kinora (Urządzenia → Szybkie logowanie) albo w Jellyfin, w Quick Connect", "Enter this code in Quick Connect on a signed-in Jellyfin device"),
        ["quickoff"] = ("Quick Connect jest wyłączony na tym serwerze", "Quick Connect is disabled on this server"),
        ["noaccount"] = ("Nie masz konta? Skontaktuj się z administratorem serwera.", "No account? Contact your server administrator."),
        ["insecure"] = ("Połączenie nieszyfrowane (http): poza domową siecią hasło można podsłuchać", "Unencrypted connection (http): outside your home network the password can be intercepted"),
        ["errauth"] = ("Błędna nazwa użytkownika lub hasło", "Wrong username or password"), ["errnet"] = ("Nie można połączyć z serwerem", "Cannot connect to the server"),
        ["errserver"] = ("Pod tym adresem nie ma serwera Jellyfin", "No Jellyfin server at this address"), ["errplay"] = ("Nie można odtworzyć tego pliku", "This file cannot be played"),
        ["errlost"] = ("Połączenie z serwerem zostało przerwane", "The connection to the server was lost"), ["errchannel"] = ("Tego kanału nie da się odtworzyć bez transkodowania", "This channel cannot be played without transcoding"),
        ["errexpired"] = ("Sesja wygasła. Zaloguj się ponownie.", "Your session has expired. Sign in again."), ["errmpv"] = ("Brakuje pliku odtwarzacza. Zainstaluj KINORA ponownie.", "A player file is missing. Reinstall KINORA."),
        ["retry"] = ("Spróbuj ponownie", "Try again"), ["empty"] = ("Nic tu jeszcze nie ma", "Nothing here yet"), ["noresults"] = ("Brak wyników", "No results"),
        ["resumefrom"] = ("Wznów od {0}", "Resume from {0}"), ["fromstart"] = ("Od początku", "From the start"), ["movie"] = ("FILM", "MOVIE"), ["series"] = ("SERIAL", "SERIES"), ["episode"] = ("ODCINEK", "EPISODE"),
        ["season"] = ("Sezon", "Season"), ["episodes"] = ("Odcinki", "Episodes"), ["cast"] = ("Obsada", "Cast"), ["similar"] = ("Podobne", "Similar"), ["people"] = ("Aktorzy", "People"), ["titles"] = ("Filmy i seriale", "Movies and series"),
        ["genre"] = ("Gatunek", "Genre"), ["production"] = ("Produkcja", "Production"), ["rating"] = ("Ocena", "Rating"), ["sound"] = ("Dźwięk", "Audio"), ["subtitles"] = ("Napisy", "Subtitles"),
        ["findsubs"] = ("Szukaj napisów…", "Search for subtitles…"), ["subsmatch"] = ("pasują do pliku", "matches the file"), ["subscount"] = ("Pobrania: {0}", "Downloads: {0}"), ["subsloading"] = ("Pobieranie napisów…", "Downloading subtitles…"),
        ["subsnone"] = ("Nie znaleziono napisów. Jeśli tak jest zawsze, sprawdź w Jellyfin wtyczkę z napisami, np. OpenSubtitles.", "No subtitles found. If this always happens, check the subtitle plugin in Jellyfin, e.g. OpenSubtitles."),
        ["subsdenied"] = ("Ten użytkownik nie może pobierać napisów. Administrator włączy to w Jellyfin, w ustawieniach użytkownika.", "This user may not download subtitles. An administrator can allow it in the Jellyfin user settings."),
        ["subsmissing"] = ("Napisy się nie pojawiły. Serwer mógł ich nie pobrać, np. z powodu limitu OpenSubtitles.", "The subtitles did not appear. The server may have failed to download them, e.g. because of the OpenSubtitles limit."),
        ["markwatched"] = ("Oznacz jako obejrzane", "Mark as watched"), ["markunwatched"] = ("Oznacz jako nieobejrzane", "Mark as unwatched"), ["addlist"] = ("Dodaj do mojej listy", "Add to my list"), ["removelist"] = ("Usuń z mojej listy", "Remove from my list"),
        ["download"] = ("Pobierz", "Download"), ["queued"] = ("W kolejce", "Queued"), ["paused"] = ("Wstrzymane", "Paused"), ["downloaded"] = ("Pobrane", "Downloaded"), ["pause"] = ("Wstrzymaj", "Pause"), ["resume"] = ("Wznów", "Resume"), ["remove"] = ("Usuń", "Remove"),
        ["removeask"] = ("Usunąć „{0}” z tego komputera?", "Remove “{0}” from this computer?"), ["downloadsempty"] = ("Pobierz film lub odcinek z jego karty, a obejrzysz go bez internetu.", "Download a movie or episode from its page to watch it offline."),
        ["space"] = ("Za mało miejsca na dysku", "Not enough disk space"), ["network"] = ("Brak połączenia z serwerem", "No connection to the server"), ["denied"] = ("Serwer nie pozwala na pobieranie", "The server does not allow downloads"),
        ["missing"] = ("Pliku nie ma już na serwerze", "The file is no longer on the server"), ["disk"] = ("Nie można zapisać pliku w tym folderze", "Cannot write to this folder"),
        ["all"] = ("Wszystko", "All"), ["unwatched"] = ("Nieobejrzane", "Unwatched"), ["started"] = ("Rozpoczęte", "In progress"), ["favorites"] = ("Ulubione", "Favorites"),
        ["sortname"] = ("A–Z", "A–Z"), ["sortadded"] = ("Ostatnio dodane", "Recently added"), ["sortyear"] = ("Od najnowszych", "Newest first"), ["sortrating"] = ("Ocena", "Rating"), ["sort"] = ("Sortuj: {0}", "Sort: {0}"), ["count"] = ("Tytuły: {0}", "Titles: {0}"),
        ["grid"] = ("Siatka", "Grid"), ["list"] = ("Lista", "List"), ["profiles"] = ("Konto i profile", "Account and profiles"), ["profileshint"] = ("Przełącz, dodaj lub usuń profil", "Switch, add or remove a profile"), ["switch"] = ("Przełącz profil", "Switch profile"),
        ["playback"] = ("Odtwarzanie", "Playback"), ["audiolang"] = ("Preferowany dźwięk", "Preferred audio"), ["sublang"] = ("Preferowane napisy", "Preferred subtitles"), ["langapp"] = ("Jak język aplikacji", "Same as the app language"), ["langfile"] = ("Jak w pliku", "As in the file"),
        ["pl"] = ("Polski", "Polish"), ["en"] = ("Angielski", "English"), ["de"] = ("Niemiecki", "German"), ["system"] = ("Systemowy", "System"), ["off"] = ("Wyłączone", "Off"),
        ["screensaver"] = ("Wygaszacz ekranu (po 2 minutach bezczynności)", "Screensaver (after 2 idle minutes)"),
        ["autoplay"] = ("Automatycznie włączaj następny odcinek", "Play the next episode automatically"), ["fill"] = ("Wypełniaj ekran (przycina obraz)", "Fill the screen (crops the picture)"), ["language"] = ("Język aplikacji", "App language"),
        ["downloaddir"] = ("Folder na pobrane filmy", "Download folder"), ["change"] = ("Zmień", "Change"), ["about"] = ("O aplikacji", "About"), ["version"] = ("Wersja {0}", "Version {0}"), ["checkupdates"] = ("Sprawdzaj aktualizacje automatycznie", "Check for updates automatically"),
        ["checknow"] = ("Sprawdź teraz", "Check now"), ["uptodate"] = ("Masz najnowszą wersję", "You have the latest version"), ["updatefail"] = ("Nie udało się sprawdzić lub pobrać aktualizacji", "Could not check for or download the update"),
        ["updateready"] = ("Dostępna wersja {0}", "Version {0} is available"), ["updatenow"] = ("Zaktualizuj teraz", "Update now"), ["updating"] = ("Pobieranie aktualizacji: {0}%", "Downloading update: {0}%"), ["license"] = ("Wolne oprogramowanie na licencji GPL-3.0", "Free software under the GPL-3.0 license"),
        ["news"] = ("Nowości", "What's new"), ["nonews"] = ("Nic nowego od ostatniego razu", "Nothing new since last time"),
        ["pin"] = ("PIN profilu", "Profile PIN"), ["pinhint"] = ("Zabezpiecz profil czterema cyframi", "Protect the profile with four digits"), ["pinset"] = ("Ustaw PIN", "Set PIN"), ["pinchange"] = ("Zmień PIN", "Change PIN"), ["pinremove"] = ("Usuń PIN", "Remove PIN"),
        ["pinenter"] = ("PIN profilu {0}", "PIN for {0}"), ["pincurrent"] = ("Obecny PIN", "Current PIN"), ["pinnew"] = ("Nowy PIN (4 cyfry)", "New PIN (4 digits)"), ["pinrepeat"] = ("Powtórz nowy PIN", "Repeat the new PIN"), ["pinwrong"] = ("Błędny PIN", "Wrong PIN"),
        ["pinforgot"] = ("Nie pamiętam PIN-u", "I forgot the PIN"), ["profileremove"] = ("Usunąć profil {0} z tego komputera? Dodasz go ponownie, logując się hasłem.", "Remove the profile {0} from this computer? You can add it again by signing in."),
        ["cancel"] = ("Anuluj", "Cancel"), ["ok"] = ("OK", "OK"), ["fullscreen"] = ("Pełny ekran", "Full screen"), ["volume"] = ("Głośność", "Volume"), ["nextepisode"] = ("Następny odcinek", "Next episode"), ["fit"] = ("Rozmiar obrazu", "Picture size"),
        ["play"] = ("Odtwórz", "Play"), ["close"] = ("Zamknij", "Close"), ["minimize"] = ("Minimalizuj", "Minimize"), ["maximize"] = ("Maksymalizuj", "Maximize"), ["premium"] = ("PREMIUM", "PREMIUM"), ["openyt"] = ("Otwórz w YouTube", "Open in YouTube"), ["notrailer"] = ("Nie znaleziono zwiastuna", "No trailer found"),
        ["offline"] = ("Bez połączenia z serwerem", "No connection to the server"), ["godownloads"] = ("Pokaż pobrane", "Show downloads"), ["previous"] = ("Poprzedni", "Previous"), ["pictures"] = ("Obraz", "Picture"),
    };

    public static string Language { get; private set; } = "pl";

    /// <param name="setting">"", "pl" albo "en".</param>
    public static void Use(string setting) =>
        Language = setting is "pl" or "en" ? setting : CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "pl" || CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl" ? "pl" : "en";

    public static string T(string key, params object[] args)
    {
        var (pl, en) = All[key];
        var text = Language == "pl" ? pl : en;
        return args.Length == 0 ? text : string.Format(text, args);
    }
}
