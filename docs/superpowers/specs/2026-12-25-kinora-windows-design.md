# Kinora dla Windows – projekt

Oznaczenia: **[U]** decyzja użytkownika, **[M]** moja decyzja, do poprawienia przy czytaniu.

## Po co
Kinora na komputer: ten sam klient Jellyfin co na Androidzie i TV, odtwarzający oryginalne pliki bez transkodowania, instalowany zwykłym instalatorem. Aplikacja i instalator mają wyglądać identycznie jak makiety **[U]**.

## Makiety (wzorzec wyglądu)
Leżą lokalnie w `windows/makiety/` i nie trafiają do publicznego repozytorium bez zgody **[M]**: **Od 25.12.2026 (wieczór) wzorcem są nowe pliki `1.png` (aplikacja) i `2.png` (instalator); starsze dwa zostają tylko dla historii.** Zmiany: menu bez ramki i bez dużego logo, baner na całą szerokość ze świetlną falą, kategorie bez kafelków, instalator w stonowanych barwach z ikonami kroków i ekranem „Instalowanie”.
- `Kinora_ Fioletowe kino premium (1).png` – ekran startowy aplikacji (1672×941),
- `Kinora_ Instalator Windows krok po kroku.png` – pięć kroków instalatora. Górna część to grafika reklamowa, nie ekran do zbudowania.

„Identycznie” dotyczy układu, proporcji, kolorów, ikon, zaokrągleń, poświat i tekstów interfejsu. Filmy, plakaty i nazwy użytkowników pochodzą z serwera. Makiety są wzorcem także przy odbiorze: zrzut aplikacji w tym samym rozmiarze porównujemy z nimi obok siebie.

## Cele pierwszej wersji
1. Wszystkie funkcje wersji na Androida: logowanie (adres, hasło, Quick Connect), „Kto ogląda?”, PIN, start, biblioteki z sortowaniem i filtrami, szukanie, karta filmu i serialu, ulubione, obejrzane, zwiastuny, ustawienia, polski i angielski. Wzorcem zachowania jest kod w `app/src/main/java/pl/kinora`.
2. Pozycje z makiety, których Android nie ma: „Pobrane”, „TV na żywo”, dzwonek, aktualizacje **[M: wynika z „identycznie”]**.
3. Własny instalator z pięcioma krokami oraz odinstalowanie.

## Poza zakresem
Emby (jest tylko na grafice reklamowej), nagrywanie i przewodnik TV, ARM64, Windows 7/8, Microsoft Store, podpis cyfrowy (brak certyfikatu, więc SmartScreen może ostrzec o nieznanym wydawcy).

## Czego nie wolno
- Prosić serwera o transkodowanie. Gdy pliku nie da się odtworzyć, pokazujemy czytelny błąd.
- Umieszczać w repozytorium haseł, adresów serwerów, kluczy i grafik z prawdziwych filmów.
- Pokazywać martwych przycisków. Pozycja bez treści na serwerze (np. TV na żywo) jest ukryta.

## Rozważane drogi
**Instalator**
1. *Całkiem własny (wybrany przez użytkownika).* Pełna zgodność z makietą, więcej pracy; pliki, rejestr i odinstalowanie piszemy i testujemy sami.
2. *Własne okno, pod spodem Inno Setup.* Ten sam wygląd, mniej ryzyka, ale zależność od Inno.
3. *Sam Inno Setup z grafikami.* Najszybszy, lecz układ i przyciski narzuca kreator.

**Aplikacja [M]**
1. *C# i WPF (.NET 10) z libmpv (wybrane).* Dowolny wygląd, dobra współpraca z mpv.
2. *Electron lub strona w WebView.* Szybszy wygląd, ale duży rozmiar i trudniejsze osadzenie mpv.
3. *Compose Desktop.* Wspólny język z Androidem, ale ekrany i odtwarzacz i tak trzeba przepisać.

## Aplikacja: wygląd
- Własna ramka okna: logo, „Premium Cinema”, pole szukania, dzwonek, awatar, minimalizuj, maksymalizuj, zamknij. Działa przeciąganie, dwuklik, zmiana rozmiaru i przyciąganie okien Windows 11.
- Menu boczne: Start, Odkrywaj, Biblioteka (rozwijana), Moja lista, Pobrane, Ustawienia; na dole profil z plakietką „PREMIUM” jako ozdobą zgodną z makietą.
- Biblioteki w menu i na kaflach to prawdziwe biblioteki serwera. Ikona wynika z typu i nazwy (filmy, seriale, bajki, anime, dokumenty; w innych przypadkach ikona ogólna).
- Start: baner z 3 pozycjami, strzałkami i kreskami; kafle bibliotek; „Kontynuuj oglądanie”; „Ostatnio dodane” z plakietką „NOWOŚĆ”. „Zobacz wszystko” otwiera pełną listę.
- Baner: losowe tytuły z tłem, zmiana co 10 s, wstrzymana pod kursorem. Plakietka „PREMIERA” dla tytułów z bieżącego roku. Plakietki jakości (4K UHD, HDR10+, Dolby Atmos) tylko na podstawie danych pliku.
- „+” na banerze dodaje do „Mojej listy”, czyli ulubionych Jellyfin.
- „Odkrywaj”: propozycje, następne odcinki i losowe tytuły. „Kto ogląda?”, logowanie, karty, ustawienia i odtwarzacz przenoszą układ z Androida w fioletowym stylu makiety.
- Szukanie znajduje filmy, seriale, odcinki i aktorów; aktor otwiera listę swoich tytułów na serwerze **[M: obiecuje to tekst pola z makiety]**.
- Minimalne okno 900×480 (jednostki po skalowaniu), żeby zmieściło się na 1920×1080 przy 200%. Poniżej 1100 szerokości menu boczne zwija się do ikon, a treść się przewija. Szersze okno pokazuje więcej kafli **[M]**.
- Grafiki własne: logo K i ikony wektorowo, zorza z górami rysowana w kodzie. Czcionka z licencją OFL najbliższa makiecie, dołączona do aplikacji.

## Aplikacja: działanie
- **Odtwarzacz:** libmpv, sprzętowe dekodowanie z przejściem na programowe, HDR przy włączonym HDR w Windows. Logo filmu, dźwięk, napisy (także obrazkowe), wznawianie, zapis postępu co 10 s oraz przy pauzie i zamknięciu, następny odcinek.
- **Klawisze:** spacja pauza, ←/→ 10 s, ↑/↓ głośność, F lub dwuklik pełny ekran, Esc wyjście, M wyciszenie. Pasek i kursor znikają po 3 s bezruchu.
- **Zwiastuny:** te same źródła i kolejność co w `tizen/js/trailer.js`. Włączają się tylko po kliknięciu „Zwiastun”, bez samoczynnego odtwarzania na banerze **[M]**. YouTube w WebView2; bez niego otwiera się przeglądarka. `docs/trailer.html` zgłasza stan tylko ramce nadrzędnej, więc trzeba go osadzić w ramce.
- **Pobrane:** przycisk na karcie filmu i odcinka pobiera oryginalny plik, zewnętrzne napisy i grafiki. Kolejka po jednym, postęp, pauza, wznawianie po przerwie, usuwanie, sprawdzenie wolnego miejsca. Domyślnie `Wideo\KINORA`, folder można zmienić. Lista należy do profilu. Gdy administrator serwera wyłączył temu kontu pobieranie, przycisku nie ma **[M]**. Pobrane działa bez sieci, a postęp wysyła się po powrocie serwera, o ile na serwerze nie ma nowszego.
- **TV na żywo:** widoczna, gdy serwer ma kanały. Lista kanałów z logo i bieżącym programem; kliknięcie odtwarza oryginalny strumień. Czego serwer nie może oddać bez transkodowania, to kończy się błędem.
- **Dzwonek:** tytuły dodane od ostatniego otwarcia listy i dostępna aktualizacja. Bez powiadomień systemowych.
- **Aktualizacje:** przy starcie i raz na dobę sprawdzenie wydań `gekomod/kinora`. Instalator pobiera się w tle, aplikacja sprawdza SHA-256 podany przez GitHub i proponuje „Zaktualizuj teraz”. Bez zgody nic się nie instaluje. Można to wyłączyć w ustawieniach. Wydanie zawiera mały plik z numerem ostatniej zmiany w `windows/`; gdy zmienił się tylko Android lub Tizen, aplikacja nie proponuje aktualizacji **[M]**.
- **Dane:** ustawienia i profile w `%LOCALAPPDATA%\KINORA`. Tokeny szyfruje Windows (DPAPI), hasła nie są zapisywane. Logi nie zawierają tokenów ani adresów.

## Instalator
Jeden plik `Kinora-Windows-Setup.exe`, okno bez systemowej ramki, wygląd z makiety:
1. **Powitanie** – grafika po lewej, „Dalej”, „Anuluj”.
2. **Licencja** – nagłówek z makiety, pod nim prawdziwa treść GPL-3.0; „Dalej” dopiero po zaznaczeniu zgody.
3. **Folder** – domyślnie `C:\Program Files\KINORA`, „Przeglądaj…”, wymagane i dostępne miejsce liczone naprawdę.
4. **Zadania** – skrót na pulpicie i w menu Start (zaznaczone), uruchomienie po zakończeniu (niezaznaczone; po zaznaczeniu Kinora uruchamia się sama zaraz po instalacji, a krok 5 nie pokazuje już pola uruchomienia).
5. **Zakończenie** – zielony znak, „Uruchom KINORA” (zaznaczone), „Zakończ”.

Między 4 a 5 jest ekran postępu, którego nie ma na makiecie, a jest potrzebny **[M]**. „Anuluj” w trakcie cofa zmiany.

Zasady:
- Wymaga zgody administratora; aplikację uruchamia potem bez uprawnień administratora.
- Pliki trafiają najpierw do folderu tymczasowego obok celu, potem następuje podmiana. Błąd przywraca poprzednią wersję.
- Niepusty obcy folder: instalacja do podfolderu `KINORA`. Lista zainstalowanych plików jest zapisywana, a odinstalowanie usuwa wyłącznie je.
- Działająca Kinora: prośba o zamknięcie, bez wymuszania.
- Wpis w „Zainstalowane aplikacje”. Odinstalowanie w tym samym stylu, z pytaniem o ustawienia (domyślnie zostają). Pobrane filmy nigdy nie są usuwane.
- Aktualizacja używa tego samego pliku, pomija kroki 1–4 i zachowuje folder oraz skróty.
- Język zgodny z systemem: polski, w innych przypadkach angielski.

## Technika [M]
- Katalog `windows/`: aplikacja (WPF, .NET 10, x64, z dołączonym środowiskiem), biblioteka bez interfejsu (API, modele, pobieranie, aktualizacje), instalator, testy.
- Instalator: WPF na .NET Framework 4.8, który jest w Windows 10 (od 1903) i 11, więc plik jest mały i niczego nie wymaga. Pliki aplikacji są w nim spakowane.
- libmpv w ustalonej wersji ze sprawdzaną sumą SHA-256, pobierany przy budowaniu.
- GitHub Actions na `windows-latest` buduje i testuje. Wydanie powstaje, gdy gotowe są Android, Tizen i Windows; wspólny numer `0.1.N`.
- GPL-3.0, z listą licencji dołączonych bibliotek.

## Testy i odbiór
- Testy jednostkowe: adresy serwera, API, PIN, pobieranie z przerwą, aktualizacje, plan instalacji i cofania.
- W Actions atrapa serwera: logowanie, start, odtwarzanie, postęp. Skrypt `scripts/jellyfin-test.sh` działa tylko na Linuksie, więc próba z prawdziwym Jellyfin jest ręczna.
- Instalator w Actions: instalacja, aktualizacja, przerwanie, odinstalowanie, brak pozostałości.
- Actions to Windows Server z narzędziami, a nie czysty system. Zgodę administratora, brak WebView2 i „niczego nie wymaga” sprawdzamy ręcznie na czystym Windows 10 i 11.
- Zrzuty ekranu startowego i pięciu kroków instalatora porównujemy z makietami lokalnie, bo makiet nie ma w repozytorium.

Gotowe, gdy na czystym Windows 10/11 można zainstalować Kinorę, zalogować się, obejrzeć film bez transkodowania, wznowić go, pobrać i obejrzeć bez sieci, zaktualizować aplikację i ją odinstalować, a wygląd zgadza się z makietami.

## Zostawione budującemu
Podział na klasy, dokładne wartości kolorów i odstępów (mierzone z makiet), wybór czcionki, sposób nałożenia sterowania na obraz mpv, format plików danych.
