# Kinora

Aplikacja do domowej biblioteki filmów i seriali na telefony, tablety, telewizory, Windows i Nintendo Switch.
Łączy się z serwerem [Jellyfin](https://jellyfin.org) albo z naszym własnym [Kinora-Server](https://github.com/gekomod/kinora-server).
Odtwarza przede wszystkim oryginalny plik, z logo filmu w odtwarzaczu, wznawianiem i wyborem ścieżek dźwięku oraz napisów.

**Strona z pobieraniem i instrukcjami:** https://gekomod.github.io/kinora/

## Pobieranie

Wszystkie pliki są w [najnowszym wydaniu](https://github.com/gekomod/kinora/releases/latest). Linki poniżej pobierają od razu:

| Urządzenie | Wymagania | Plik |
|---|---|---|
| Telefon i nowsze Android TV | Android 8.0+ | [kinora-arm64-v8a.apk](https://github.com/gekomod/kinora/releases/latest/download/kinora-arm64-v8a.apk) |
| Starsze Android TV | Android 8.0+ | [kinora-armeabi-v7a.apk](https://github.com/gekomod/kinora/releases/latest/download/kinora-armeabi-v7a.apk) |
| Android TV z Androidem 7 (np. Sony Bravia z 2015) | Android 7.0 | [kinora-armeabi-v7a-android7.apk](https://github.com/gekomod/kinora/releases/latest/download/kinora-armeabi-v7a-android7.apk) |
| Android, gdy nie wiesz | Android 8.0+ | [kinora-universal.apk](https://github.com/gekomod/kinora/releases/latest/download/kinora-universal.apk) |
| Samsung TV 2018 | Tizen 4.0 | [Kinora-Samsung-Tizen4.wgt](https://github.com/gekomod/kinora/releases/latest/download/Kinora-Samsung-Tizen4.wgt) |
| Samsung TV od 2019 | Tizen 5.0+ | [Kinora-Samsung-Tizen5.wgt](https://github.com/gekomod/kinora/releases/latest/download/Kinora-Samsung-Tizen5.wgt) |
| LG TV od 2016 | webOS 3.0+ | [Kinora-LG-webOS.ipk](https://github.com/gekomod/kinora/releases/latest/download/Kinora-LG-webOS.ipk) |
| Windows | Windows 10 (1903+) i 11, 64-bit | [Kinora-Windows-Setup.exe](https://github.com/gekomod/kinora/releases/latest/download/Kinora-Windows-Setup.exe) |
| Nintendo Switch | Atmosphère | [Kinora.nro](https://github.com/gekomod/kinora/releases/latest/download/Kinora.nro) |
| iPhone i iPad | iOS i iPadOS 16+ | [Kinora-iOS.ipa](https://github.com/gekomod/kinora/releases/latest/download/Kinora-iOS.ipa) |

## Instalacja

- **Android i Android TV:** otwórz plik APK i pozwól na instalację z nieznanych źródeł.
- **Samsung TV:** tryb dewelopera i Apps2Samsung, krok po kroku w [tizen/README.md](tizen/README.md).
- **LG TV:** tryb dewelopera i webOS Dev Manager, patrz [webos/README.md](webos/README.md).
- **Windows:** uruchom instalator, patrz [windows/README.md](windows/README.md).
- **Nintendo Switch:** skopiuj plik do `/switch/` na karcie SD, patrz [switch/README.md](switch/README.md).
- **iPhone i iPad:** zainstaluj plik przez AltStore lub Sideloadly, patrz [ios/README.md](ios/README.md).

## Serwer

Kinora potrzebuje serwera z filmami. W aplikacji podajesz jego adres, login i hasło, a przy obu serwerach robi się to tak samo.

### Współpraca z Jellyfin

Kinora korzysta ze zwykłego API Jellyfin, więc na serwerze nie trzeba nic doinstalowywać.
Biblioteki, konta, postęp oglądania i ulubione pozostają na serwerze.
Niektóre funkcje zależą od jego ustawień:

- **Transkodowanie** (Samsung, LG, Switch): użytkownik musi mieć na nie zgodę.
- **Szukanie napisów** (Android, iPhone i iPad, telewizory, Windows): potrzebna jest wtyczka, np. OpenSubtitles, i zgoda użytkownika na zarządzanie napisami.
- **Logowanie kodem** (Android, iPhone i iPad, Windows, a w wersjach nowszych niż 0.1.58 także telewizory i Switch): Quick Connect musi być włączony.

### Kinora-Server

[Kinora-Server](https://github.com/gekomod/kinora-server) to nasz autorski serwer filmów i seriali, pisany z myślą o aplikacjach Kinora.
Nie wymaga Jellyfin i ma własny panel w przeglądarce.

- Opisy i okładki z TMDB, a nowe pliki pojawiają się w bibliotece same.
- Każdy użytkownik ma własny postęp, „Oglądaj dalej”, obejrzane i ulubione.
- Oceny IMDb przy filmach i serialach.
- Logowanie kodem: aplikacja pokazuje 6 cyfr, a Ty wpisujesz je w panelu (Urządzenia → „Szybkie logowanie”).
- Napisy leżące obok filmu i zaszyte w pliku.
- Transkodowanie dla telewizorów i Switcha, gdy same nie odtworzą pliku.

Najprościej uruchomić go w Dockerze (amd64 i arm64):

```bash
curl -O https://raw.githubusercontent.com/gekomod/kinora-server/main/docker-compose.yml
# popraw w nim ścieżki do filmów
docker compose up -d
```

Potem otwórz panel `http://IP_SERWERA:8787` i załóż konto administratora. Dodaj tam też swój darmowy klucz TMDB, bo bez niego filmy nie dostaną z TMDB opisów i okładek.
W aplikacji wpisz adres `IP_SERWERA:8787` oraz login i hasło z panelu.
Szczegóły i instalacja bez Dockera są w [README serwera](https://github.com/gekomod/kinora-server#readme).

Szukanie napisów w sieci i telewizja na żywo działają na razie tylko z Jellyfin.

## Co potrafi

- **Profile** w stylu „Kto ogląda?” (Android, iPhone i iPad, telewizory, Windows).
- **Oryginalny plik bez transkodowania** na Androidzie, iPhonie, iPadzie i Windows.
  Wyjątek: Sony Bravia z Androidem 7 prosi serwer o lżejszy obraz (do 1080p lub 720p), gdy film jest za duży albo klatkuje.
  Telewizory Samsung i LG oraz Switch proszą serwer o transkodowanie tylko wtedy, gdy same nie dają rady.
- **Szukanie napisów** w menu napisów odtwarzacza (Android, iPhone i iPad, telewizory, Windows).
  Działa z serwerem Jellyfin, patrz [Współpraca z Jellyfin](#współpraca-z-jellyfin).
- **Prośby o filmy** pod wynikami szukania i przycisk **„Pomiń czołówkę”** (Android, Samsung, LG i przeglądarka).
  Działają z serwerem Kinora-Server; czołówki wymagają włączonego pluginu „Pomiń czołówkę”.
- **Języki:** polski, angielski i niemiecki (Android, iPhone i iPad, Samsung, LG, Switch).
- **Pilot Magic** na LG: kursor, kółko i przewijanie po pasku filmu.
- **Wygaszacz ekranu** na wszystkich platformach poza iPhone'em i iPadem: po 2 minutach bezczynności tła filmów i seriali z tytułem i zegarem. Nie włącza się w czasie odtwarzania; można go wyłączyć w ustawieniach.

## Stan testów

Aplikacje są sprawdzane automatycznie, w większości z testowym serwerem i w przeglądarce lub emulatorze.
Wersja na **LG** została sprawdzona na dwóch telewizorach.
Na prawdziwym sprzęcie nie wszystko było jeszcze sprawdzone, w szczególności wersje na **Nintendo Switch** oraz **iPhone'a i iPada**.
Błędy zgłaszaj w [Issues](https://github.com/gekomod/kinora/issues): napisz, na jakim urządzeniu i na którym ekranie.

## Budowanie

| Wersja | Polecenie |
|---|---|
| Android | `gradle testDebugUnitTest assembleDebug` (JDK 17+, Gradle 9.9, Android SDK) |
| Samsung | `tizen/package.sh` |
| LG | `webos/package.sh` |
| Windows | `windows/build.ps1` (.NET SDK 10, 7-Zip) |
| Switch | `switch/build.sh` (devkitPro) |
| iPhone i iPad | `ios/project.yml` (Mac, Xcode 16, XcodeGen) |

GitHub Actions po każdej zmianie w `main` buduje wszystko poza wersją na iPhone'a i iPada i publikuje wydanie.
Wersja na iPhone'a i iPada powstaje na życzenie, a pozostałe wydania zawierają jej ostatni gotowy plik:
Actions → build → Run workflow → zaznacz „iPhone i iPad”, albo `gh workflow run build.yml -f ios=true`.

### Stały podpis APK

Żeby aktualizacje instalowały się na wierzch, dodaj sekrety repozytorium `KEYSTORE_BASE64`, `KEYSTORE_PASSWORD` i `KEY_ALIAS`.
Bez nich każde wydanie ma inny klucz i przed aktualizacją trzeba odinstalować aplikację.

## Licencja

[GPL-3.0](LICENSE). Kinora i Kinora-Server nie są częścią projektu Jellyfin.
