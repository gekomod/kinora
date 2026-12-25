# Kinora – projekt aplikacji

## Po co
Własny klient Jellyfin na Androida: odtwarza oryginalne pliki bez transkodowania i ma ładny odtwarzacz z logo filmu.

## Zakres pierwszej wersji
- Jedna aplikacja (APK) na telefon i Android TV.
- Logowanie: adres serwera, login i hasło.
- Ekran główny: „Oglądaj dalej”, „Następne odcinki”, ostatnio dodane.
- Biblioteki filmów i seriali, wyszukiwarka, strona tytułu (sezony i odcinki).
- Odtwarzacz: logo filmu (bez logo: tytuł tekstem), pauza, przewijanie, wybór dźwięku i napisów, wznawianie, zapis postępu na serwerze.
- Telefon: gesty (przewijanie, głośność, jasność). TV: pełna obsługa pilotem.
- Interfejs po polsku i angielsku.

## Wygląd (zatwierdzony kierunek, szczegóły po mojej stronie)
- Ekran „Kto ogląda?” z kafelkami profili. Profil to konto Jellyfin zapamiętane na urządzeniu; hasło podaje się raz, potem wystarczy wybrać kafelek.
- Reszta: klimat serwisów filmowych typu Disney+: granatowe tło, duży baner z logo tytułu, poziome rzędy kafli, powiększenie i jasna ramka pod fokusem.
- Własna nazwa, kolory i grafiki, bez kopiowania cudzych znaków.

## Odtwarzanie
- Zawsze Direct Play. Aplikacja nigdy nie prosi serwera o transkodowanie.
- mpv z FFmpeg wbudowany w APK: sprzętowe dekodowanie, a gdy się nie da, programowe.
- Gdy pliku nie da się odtworzyć, pojawia się czytelny błąd, bez cichego transkodowania.
- Ograniczenia: słabe urządzenie może nie udźwignąć np. 4K AV1; Dolby Vision i przekazywanie dźwięku (passthrough) zależą od sprzętu i nie są obiecane w pierwszej wersji.

## Poza zakresem (na później)
- Aplikacja na Samsung TV (Tizen): osobny projekt, kod Androida tam nie zadziała.
- Pobieranie offline, Jellyseerr, pomijanie intro, muzyka, telewizja na żywo, wielu użytkowników.

## Rozważane drogi
1. **Własna aplikacja od zera (wybrana):** pełna swoboda wyglądu, więcej pracy.
2. **Fork Findroida:** szybszy start, ale cudzy kod i układ.

## Technika (moje decyzje)
- Kotlin, Jetpack Compose (TV: własna obsługa fokusu).
- Własny, mały klient API Jellyfin (OkHttp), libmpv 1.1.0 dla Androida.
- Licencja GPL-3.0 (bezpieczny wybór przy mpv/FFmpeg).
- GitHub Actions buduje i testuje APK; gotowy plik do pobrania z GitHuba.
- Repozytorium jest publiczne: żadnych haseł, adresów serwerów ani kluczy w kodzie.

## Kiedy uznajemy za gotowe
Na telefonie i TV można się zalogować, znaleźć film, obejrzeć go bez transkodowania i wznowić od tego samego miejsca.
