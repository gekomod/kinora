# Kinora dla Samsung TV (Tizen 4.0+, modele od 2018 r.)

## Instalacja
1. Na telewizorze włącz tryb dewelopera (Apps, wpisz 12345) i podaj adres IP komputera.
2. Na komputerze zainstaluj [Apps2Samsung](https://github.com/Apps2Samsung/Apps2Samsung).
3. Pobierz `Kinora-Samsung-Tizen4.wgt` (telewizory z 2018 r.) lub `Kinora-Samsung-Tizen5.wgt` (od 2019 r.) z [najnowszego wydania](https://github.com/gekomod/kinora/releases/latest),
   wybierz go jako własny plik i naciśnij Install (za pierwszym razem poprosi o konto Samsung).

## Aktualizacje
Po pierwszej instalacji Kinora aktualizuje się sama: przy starcie sprawdza najnowsze wydanie na GitHubie, pobiera sam kod (`Kinora-Samsung.json`), porównuje jego sumę SHA-256 z podaną przez GitHub i używa go od następnego uruchomienia.
Gdy nowy kod nie ruszy, wraca poprzedni. Stan widać w Ustawieniach → Aktualizacje.
Ręcznej instalacji wymagają tylko zmiany samej paczki: `config.xml`, `index.html`, ikony i `boot.js`. Wtedy trzeba zwiększyć `SHELL` w `boot.js`.
Paczki starsze niż 0.1.125 nie potrafią uruchomić pobranego kodu (czarny ekran po ponownym włączeniu), więc raz trzeba zainstalować nowszą z komputera.

## Języki
Polski, angielski i niemiecki: domyślnie jak w telewizorze, do zmiany w Ustawieniach.

## Kodeki
Odtwarza sprzęt telewizora (AVPlay), najpierw oryginalny plik. Wyjątek: filmy DivX i Xvid, które serwer Kinory (od 0.6.67) oznaczył jako nierówno zapisane. Na Samsungu się tną, więc obraz od razu przygotowuje serwer.
Gdy telewizor nie daje rady (DTS, TrueHD, na LG także Opus, albo nieobsługiwany obraz), Kinora prosi serwer o transkodowanie.
Można to wyłączyć w Ustawieniach. Użytkownik w Jellyfin musi mieć pozwolenie na transkodowanie.
Napisy tekstowe działają; obrazkowe (PGS, VobSub) nie.

## Budowanie
`./package.sh 0.1.0` tworzy `Kinora.wgt`. Testy: `node --test test/lib.test.js` i `node test/e2e.js` (Playwright).

## Zwiastun na banerze
Włącza się po 10 s na jednej pozycji. Pliki zwiastunów z serwera Jellyfin grają od razu.
Zwiastuny z YouTube wymagają strony `docs/trailer.html` udostępnionej przez GitHub Pages
(Settings → Pages → Deploy from a branch → `main`, folder `/docs`).
