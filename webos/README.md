# Kinora na LG (webOS 3.0 i nowsze, telewizory od 2016 r.)

Ten sam kod co w `tizen/`, przerobiony dla starego Chromium (38) przez `build.js`.

## Instalacja
1. Na telewizorze zainstaluj z LG Content Store aplikację **Developer Mode**, zaloguj się kontem LG Developer i włącz tryb.
2. Na komputerze uruchom [webOS Dev Manager](https://github.com/webosbrew/dev-manager-desktop), dodaj telewizor.
3. Wybierz **Install** i wskaż `Kinora-LG-webOS.ipk` z wydania.

Tryb developera wygasa: trzeba go co jakiś czas przedłużać w aplikacji Developer Mode, inaczej telewizor usunie aplikację.

## Budowanie i test
    npm install
    ./package.sh 0.1.0 Kinora-LG-webOS.ipk
    node build.js && ATOM=/ścieżka/atom-shell-0.19.0/atom xvfb-run -a -s "-screen 0 1920x1080x24" node test/run.js

## Pilot Magic

Kursor zaznacza to, na co wskazuje; kółko przewija listy, a w odtwarzaczu film o 10 s. Po pasku filmu można klikać i przeciągać, klik w obraz pauzuje. „Wstecz” na ekranie głównym oddaje sterowanie telewizorowi: od webOS 6.0 pyta on o wyjście, starszy pokazuje swój ekran główny.

Zwiastuny na banerze grają z pliku na serwerze albo z linku do YouTube w opisie filmu. W odróżnieniu od Samsunga aplikacja nie szuka ich sama w YouTube.

Telewizory z 2015 r. (webOS 2.0): paczka zawiera przedrostki CSS dla ich silnika, ale nie była na takim telewizorze ani w takim silniku sprawdzona.

