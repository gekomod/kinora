# Kinora

Alternatywny klient [Jellyfin](https://jellyfin.org) na telefony, telewizory, Windows i Nintendo Switch.
Odtwarza przede wszystkim oryginalny plik, z logo filmu w odtwarzaczu, wznawianiem i wyborem ścieżek dźwięku oraz napisów.

**Strona z pobieraniem i instrukcjami:** https://gekomod.github.io/kinora/

## Pobieranie

Wszystkie pliki są w [najnowszym wydaniu](https://github.com/gekomod/kinora/releases/latest). Linki poniżej pobierają od razu:

| Urządzenie | Wymagania | Plik |
|---|---|---|
| Telefon i nowsze Android TV | Android 8.0+ | [kinora-arm64-v8a.apk](https://github.com/gekomod/kinora/releases/latest/download/kinora-arm64-v8a.apk) |
| Starsze Android TV | Android 8.0+ | [kinora-armeabi-v7a.apk](https://github.com/gekomod/kinora/releases/latest/download/kinora-armeabi-v7a.apk) |
| Android, gdy nie wiesz | Android 8.0+ | [kinora-universal.apk](https://github.com/gekomod/kinora/releases/latest/download/kinora-universal.apk) |
| Samsung TV 2018 | Tizen 4.0 | [Kinora-Samsung-Tizen4.wgt](https://github.com/gekomod/kinora/releases/latest/download/Kinora-Samsung-Tizen4.wgt) |
| Samsung TV od 2019 | Tizen 5.0+ | [Kinora-Samsung-Tizen5.wgt](https://github.com/gekomod/kinora/releases/latest/download/Kinora-Samsung-Tizen5.wgt) |
| LG TV od 2016 | webOS 3.0+ | [Kinora-LG-webOS.ipk](https://github.com/gekomod/kinora/releases/latest/download/Kinora-LG-webOS.ipk) |
| Windows | Windows 10 (1903+) i 11, 64-bit | [Kinora-Windows-Setup.exe](https://github.com/gekomod/kinora/releases/latest/download/Kinora-Windows-Setup.exe) |
| Nintendo Switch | Atmosphère | [Kinora.nro](https://github.com/gekomod/kinora/releases/latest/download/Kinora.nro) |

## Instalacja

- **Android i Android TV:** otwórz plik APK i pozwól na instalację z nieznanych źródeł.
- **Samsung TV:** tryb dewelopera i Apps2Samsung, krok po kroku w [tizen/README.md](tizen/README.md).
- **LG TV:** tryb dewelopera i webOS Dev Manager, patrz [webos/README.md](webos/README.md).
- **Windows:** uruchom instalator, patrz [windows/README.md](windows/README.md).
- **Nintendo Switch:** skopiuj plik do `/switch/` na karcie SD, patrz [switch/README.md](switch/README.md).

## Co potrafi

- **Profile** w stylu „Kto ogląda?” (Android, telewizory, Windows).
- **Oryginalny plik bez transkodowania** na Androidzie i Windows.
  Telewizory Samsung i LG oraz Switch proszą serwer o transkodowanie tylko wtedy, gdy same nie dają rady.
- **Szukanie napisów** w menu napisów odtwarzacza (Android, telewizory, Windows).
  Szuka serwer, więc potrzebna jest w Jellyfin wtyczka, np. OpenSubtitles, a użytkownik musi mieć zgodę na zarządzanie napisami.
- **Języki:** polski, angielski i niemiecki (Android, Samsung, LG, Switch).
- **Pilot Magic** na LG: kursor, kółko i przewijanie po pasku filmu.
- **Wygaszacz ekranu** na wszystkich platformach: po 2 minutach bezczynności tła filmów i seriali z tytułem i zegarem. Nie włącza się w czasie odtwarzania; można go wyłączyć w ustawieniach (na Switchu kafelkiem w rzędzie „Biblioteki”).

## Stan testów

Aplikacje są sprawdzane automatycznie, w większości z testowym serwerem i w przeglądarce lub emulatorze.
Wersja na **LG** została sprawdzona na dwóch telewizorach.
Na prawdziwym sprzęcie nie wszystko było jeszcze sprawdzone, w szczególności wersja na **Nintendo Switch**.
Błędy zgłaszaj w [Issues](https://github.com/gekomod/kinora/issues): napisz, na jakim urządzeniu i na którym ekranie.

## Budowanie

| Wersja | Polecenie |
|---|---|
| Android | `gradle testDebugUnitTest assembleDebug` (JDK 17+, Gradle 9.9, Android SDK) |
| Samsung | `tizen/package.sh` |
| LG | `webos/package.sh` |
| Windows | `windows/build.ps1` (.NET SDK 10, 7-Zip) |
| Switch | `switch/build.sh` (devkitPro) |

GitHub Actions buduje wszystko po każdej zmianie w `main` i publikuje wydanie.

### Stały podpis APK

Żeby aktualizacje instalowały się na wierzch, dodaj sekrety repozytorium `KEYSTORE_BASE64`, `KEYSTORE_PASSWORD` i `KEY_ALIAS`.
Bez nich każde wydanie ma inny klucz i przed aktualizacją trzeba odinstalować aplikację.

## Licencja

[GPL-3.0](LICENSE). Kinora nie jest częścią projektu Jellyfin.
