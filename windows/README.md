# Kinora dla Windows

Klient Jellyfin na Windows 10 (od wersji 1903) i 11, 64-bit. Zawsze odtwarza oryginalny plik, bez transkodowania.

## Instalacja
Pobierz `Kinora-Windows-Setup.exe` z [najnowszego wydania](https://github.com/gekomod/kinora/releases/latest) i uruchom.
Instalator nie ma podpisu cyfrowego, więc Windows może pokazać ostrzeżenie „Nieznany wydawca”: wybierz „Więcej informacji”, potem „Uruchom mimo to”.

Kolejne wersje KINORA proponuje sama (można to wyłączyć w ustawieniach). Odinstalowanie: Ustawienia Windows → Aplikacje.

## Klawisze w odtwarzaczu
| Klawisz | Działanie |
|---|---|
| Spacja | pauza |
| ← → | 10 sekund wstecz lub naprzód |
| ↑ ↓ lub kółko myszy | głośność |
| M | wyciszenie |
| F, F11 lub dwuklik | pełny ekran |
| Esc | wyjście z pełnego ekranu, potem z filmu |

## Gdzie są dane
Ustawienia i profile: `%LOCALAPPDATA%\KINORA` (tokeny logowania zaszyfrowane przez Windows). Pobrane filmy: `Wideo\KINORA`, folder można zmienić.

## Budowanie
Potrzebne: .NET SDK 10 i 7-Zip.

```powershell
cd windows
./libmpv.ps1                  # pobiera libmpv i sprawdza sumę kontrolną
dotnet test Kinora.Tests      # testy z atrapą serwera
./build.ps1                   # out/Kinora-Windows-Setup.exe
```

| Katalog | Zawartość |
|---|---|
| `Kinora.Core` | API serwera, profile, pobieranie, aktualizacje |
| `Kinora.App` | okna i odtwarzacz (WPF, libmpv) |
| `Kinora.Setup` | instalator i dezinstalator (.NET Framework 4.8, jest w Windows) |
| `Kinora.Mock` | atrapa serwera Jellyfin do testów |
| `Shared` | motyw, logo i grafika wspólna dla aplikacji i instalatora |

Instalator rozumie `/silent`, `/dir=ścieżka` i `/update`; `Uninstall.exe` rozumie `/silent`.
Licencje składników: [LICENSES.md](LICENSES.md).
