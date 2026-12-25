using System.Globalization;

namespace Kinora.Setup
{
    /// <summary>Teksty instalatora; polskie są słowo w słowo z makiety.</summary>
    static class Texts
    {
        public static bool Polish = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl";
        static string T(string pl, string en) => Polish ? pl : en;

        public static string Window => T("Instalator – KINORA", "Setup – KINORA");
        public static string WindowRemove => T("Odinstalowanie – KINORA", "Uninstall – KINORA");
        public static string Back => T("< Wstecz", "< Back");
        public static string Next => T("Dalej >", "Next >");
        public static string Cancel => T("Anuluj", "Cancel");
        public static string Finish => T("Zakończ", "Finish");
        public static string Close => T("Zamknij", "Close");
        public static string Minimize => T("Minimalizuj", "Minimize");
        public static string Retry => T("Spróbuj ponownie", "Try again");
        public static string Remove => T("Odinstaluj", "Uninstall");

        public static string Welcome => T("Witamy w instalatorze\nKINORA", "Welcome to\nKINORA Setup");
        public static string Welcome1 => T("Ten program zainstaluje aplikację KINORA\nna Twoim komputerze.", "This program will install KINORA\non your computer.");
        public static string Welcome2 => T("Zalecane jest zamknięcie wszystkich\ninnych aplikacji przed rozpoczęciem instalacji.", "It is recommended that you close all other\napplications before continuing.");

        public static string License => T("Umowa licencyjna", "License agreement");
        public static string LicenseHint => T("Przeczytaj poniższą umowę licencyjną. Aby kontynuować,\nzaakceptuj jej warunki.", "Please read the license agreement below.\nAccept its terms to continue.");
        public static string LicenseName => T("Licencja KINORA", "KINORA license");
        public static string LicenseGeneral => T("1. Postanowienia ogólne", "1. General terms");
        public static string LicenseBody => T(
            "KINORA jest aplikacją przeznaczoną do zarządzania\ni odtwarzania treści multimedialnych (filmy, seriale, bajki,\nanime, dokumenty).\n\nFilmy pochodzą z Twojego własnego serwera Jellyfin. Aplikacja sama nie zawiera ani nie udostępnia żadnych filmów.\n\nKINORA jest wolnym oprogramowaniem na licencji GNU GPL w wersji 3. Wolno jej używać, kopiować ją i zmieniać na warunkach tej licencji. Program jest dostarczany bez żadnej gwarancji. Licencje użytych składników są w folderze programu, w pliku LICENSES.md.",
            "KINORA is an application for managing and playing multimedia content (movies, series, cartoons, anime, documentaries) from your own Jellyfin server. It does not contain or provide any movies.\n\nKINORA is free software under the GNU GPL version 3. You may use, copy and modify it under the terms of that license. The program comes without any warranty. The licenses of its components are in LICENSES.md in the program folder.");
        public static string LicenseFull => T("2. Pełna treść licencji (oryginał w języku angielskim)", "2. Full text of the license");
        public static string Accept => T("Akceptuję warunki umowy licencyjnej", "I accept the terms of the license agreement");

        public static string Folder => T("Wybierz lokalizację instalacji", "Choose the install location");
        public static string FolderHint => T("Gdzie ma zostać zainstalowana aplikacja KINORA?", "Where should KINORA be installed?");
        public static string Browse => T("Przeglądaj...", "Browse...");
        public static string Needed(string size) => T("Wymagane miejsce: ", "Required space: ") + size;
        public static string Free(string size) => T("Dostępne miejsce: ", "Available space: ") + size;
        public static string Subfolder(string path) => T("Ten folder zawiera inne pliki. KINORA trafi do:\n", "This folder contains other files. KINORA will go to:\n") + path;
        public static string NoSpace => T("Na tym dysku jest za mało miejsca.", "There is not enough space on this disk.");
        public static string PathError(Engine.PathError e)
        {
            switch (e)
            {
                case Engine.PathError.Empty: return T("Podaj folder.", "Enter a folder.");
                case Engine.PathError.NotFull: return T("Podaj pełną ścieżkę na dysku tego komputera, np. C:\\Program Files\\KINORA.", "Enter a full path on this computer, e.g. C:\\Program Files\\KINORA.");
                case Engine.PathError.Drive: return T("Tego dysku nie ma w komputerze.", "This drive does not exist.");
                case Engine.PathError.Taken: return T("Ten folder jest zajęty przez inne pliki. Wybierz inny.", "This folder is used by other files. Choose another one.");
                default: return T("Tego folderu nie można użyć. Wybierz inny.", "This folder cannot be used. Choose another one.");
            }
        }

        public static string Tasks => T("Dodatkowe zadania", "Additional tasks");
        public static string TasksHint => T("Zaznacz, które dodatkowe zadania mają zostać wykonane\npodczas instalacji.", "Select the additional tasks to perform\nduring installation.");
        public static string Desktop => T("Utwórz skrót na pulpicie", "Create a desktop shortcut");
        public static string StartMenu => T("Utwórz skrót w menu Start", "Create a Start menu shortcut");
        public static string RunAfter => T("Uruchom KINORA po zakończeniu instalacji", "Launch KINORA when setup finishes");

        public static string Installing => T("Instalowanie", "Installing");
        public static string Updating => T("Aktualizowanie", "Updating");
        public static string InstallingHint => T("Trwa instalowanie aplikacji KINORA. Proszę czekać...", "KINORA is being installed. Please wait...");
        public static string UpdatingHint => T("Trwa aktualizowanie aplikacji KINORA. Proszę czekać...", "KINORA is being updated. Please wait...");
        public static string Copying => T("Kopiowanie plików...", "Copying files...");
        public static string Undoing => T("Cofanie zmian…", "Undoing changes…");
        public static string Running => T("KINORA jest uruchomiona.\nZamknij ją, aby kontynuować.", "KINORA is running.\nClose it to continue.");
        public static string Failed => T("Nie udało się zainstalować KINORA", "KINORA could not be installed");
        public static string FailedHint => T("Wszystkie zmiany zostały cofnięte. Zamknij inne programy i spróbuj ponownie.", "All changes have been undone. Close other programs and try again.");
        public static string Broken => T("Plik instalatora jest uszkodzony. Pobierz go ponownie.", "The setup file is damaged. Download it again.");

        public static string Done => T("Zakończono instalację\nKINORA", "KINORA has been\ninstalled");
        public static string DoneHint => T("Aplikacja została pomyślnie zainstalowana\nna Twoim komputerze.", "KINORA was successfully installed\non your computer.");
        public static string Launch => T("Uruchom KINORA", "Launch KINORA");

        public static string RemoveTitle => T("Odinstalować KINORA?", "Uninstall KINORA?");
        public static string RemoveHint => T("Program zostanie usunięty z tego komputera.\nPobrane filmy zostaną na dysku.", "The program will be removed from this computer.\nDownloaded movies will stay on the disk.");
        public static string RemoveSettings => T("Usuń także ustawienia i zapisane profile", "Also remove settings and saved profiles");
        public static string Removed => T("KINORA została\nodinstalowana", "KINORA has been\nuninstalled");
        public static string RemovedHint => T("Dziękujemy za korzystanie z aplikacji.", "Thank you for using the app.");
        public static string RemoveFailed => T("Nie udało się usunąć wszystkich plików", "Some files could not be removed");
        public static string RemoveFailedHint => T("Zamknij KINORA i inne programy, a potem spróbuj ponownie.", "Close KINORA and other programs, then try again.");
        public static string NotInstalled => T("KINORA nie jest zainstalowana.", "KINORA is not installed.");
    }
}
