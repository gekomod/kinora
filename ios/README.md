# Kinora na iPhone'a i iPada

Aplikacja w SwiftUI z odtwarzaczem mpv ([MPVKit](https://github.com/mpvkit/MPVKit)). Działa od iOS 16.

## Instalacja bez App Store

Plik `Kinora-iOS.ipa` nie jest podpisany. Podpisuje go program instalujący, Twoim kontem Apple.

1. Zainstaluj na komputerze [AltStore](https://altstore.io) albo [Sideloadly](https://sideloadly.io).
2. Podłącz iPhone'a lub iPada kablem i zaufaj komputerowi.
3. Wskaż programowi plik `Kinora-iOS.ipa`.
4. Na iPhonie włącz **Ustawienia → Prywatność i ochrona → Tryb dewelopera**, a potem zaufaj swojemu kontu w **Ustawienia → Ogólne → VPN i zarządzanie urządzeniem**.
5. Przy pierwszym połączeniu zgódź się na dostęp do sieci lokalnej, inaczej Kinora nie zobaczy domowego serwera.

Z darmowym kontem Apple podpis działa 7 dni. Potem trzeba go odnowić; AltStore robi to sam, gdy telefon i komputer są w tej samej sieci.

## Budowanie

Potrzebny jest Mac z Xcode 16 i [XcodeGen](https://github.com/yonaskolb/XcodeGen):

```
cd ios
xcodegen generate
open Kinora.xcodeproj
```

Bez Maca buduje GitHub: `.github/workflows/ios.yml` tworzy plik `.ipa` i sprawdza aplikację w symulatorze iPhone'a i iPada, z udawanym serwerem `tizen/test/mock.js`.

Teksty pochodzą z aplikacji na Androida: po ich zmianie uruchom `python ios/scripts/strings.py`.
