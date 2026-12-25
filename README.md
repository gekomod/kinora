# Kinora

Klient [Jellyfin](https://jellyfin.org) na telefony z Androidem i Android TV (Android 8.0+).

- Zawsze Direct Play: oryginalny plik, bez transkodowania na serwerze.
- Kodeki w aplikacji (mpv + FFmpeg).
- Profile w stylu „Kto ogląda?”, logo filmu w odtwarzaczu, napisy i ścieżki audio, wznawianie.

## Instalacja
Pobierz APK z [najnowszego wydania](https://github.com/gekomod/kinora/releases/latest):
`arm64-v8a` (telefony, nowsze TV), `armeabi-v7a` (starsze TV), `universal` (gdy nie wiesz).

## Samsung TV (Tizen)
Patrz [tizen/README.md](tizen/README.md).

## Stały podpis (żeby aktualizacje instalowały się na wierzch)
Dodaj sekrety repozytorium: `KEYSTORE_BASE64`, `KEYSTORE_PASSWORD`, `KEY_ALIAS`.
Bez nich każde wydanie ma inny klucz i przed aktualizacją trzeba odinstalować aplikację.

## Budowanie
`gradle testDebugUnitTest assembleDebug` (JDK 17+, Gradle 9.9, Android SDK).

## Licencja
GPL-3.0.
