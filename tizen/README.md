# Kinora dla Samsung TV (Tizen 5.0+, modele od 2019 r.)

## Instalacja
1. Na telewizorze włącz tryb dewelopera (Apps, wpisz 12345) i podaj adres IP komputera.
2. Na komputerze zainstaluj [Apps2Samsung](https://github.com/Apps2Samsung/Apps2Samsung).
3. Pobierz `Kinora-Samsung.wgt` z [najnowszego wydania](https://github.com/gekomod/kinora/releases/latest),
   wybierz go jako własny plik i naciśnij Install (za pierwszym razem poprosi o konto Samsung).

## Kodeki
Odtwarza sprzęt telewizora (AVPlay), zawsze oryginalny plik, bez transkodowania.
Czego telewizor nie obsługuje (na wielu modelach DTS i TrueHD), tego nie zagra.
Napisy tekstowe działają; obrazkowe (PGS, VobSub) nie.

## Budowanie
`./package.sh 0.1.0` tworzy `Kinora.wgt`. Testy: `node --test test/lib.test.js` i `node test/e2e.js` (Playwright).
