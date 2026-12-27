# Kinora na Nintendo Switch

Pierwsza, prosta wersja: logowanie, „Kontynuuj oglądanie”, biblioteki, seriale i odtwarzacz (PL/EN/DE). Switch nie ma polskiego wśród języków systemu, więc język wybiera się w aplikacji: przycisk „Language” na ekranie logowania albo kafelek w wierszu „Biblioteki”.

## Instalacja

1. Potrzebna jest konsola z własnym oprogramowaniem (Atmosphère). Uwaga: modyfikacje grożą blokadą konta w usługach Nintendo.
2. Skopiuj `Kinora.nro` na kartę SD do folderu `/switch/`.
3. Uruchom hbmenu przez dowolną grę (przytrzymaj **R** podczas jej włączania), a nie z Albumu: z Albumu aplikacja ma za mało pamięci na filmy.

## Sterowanie

| Przycisk | Działanie |
|---|---|
| A | wybierz / pauza |
| B | wstecz |
| ← → | przewiń o 10 s |
| ↑ ↓ | głośność, 0–200% |
| L / R | przewiń o 60 s |
| Y / X | ścieżka dźwięku / napisy |
| X na ekranie głównym | ustawienia (też zębatka w prawym górnym rogu) |
| + | wyjście |

Gdy konsola nie stoi w stacji dokującej, działa też dotyk: stuknięcie wybiera, przesunięcie palcem przewija listy, a w filmie stuknięcie pokazuje przyciski i pasek, po którym można przeciągać. Przesunięcie palcem w bok po obrazie przewija film (cała szerokość ekranu to 2 minuty). W górę i w dół po lewej połowie zmienia jasność, po prawej głośność. Dwa stuknięcia to pauza, a przytrzymany palec przyspiesza film dwa razy. Przyciski ekranowe znikają po użyciu pada.

Powyżej 100% dźwięk jest wzmacniany ponad głośność ustawioną przyciskami konsoli, więc najpierw daj ją na maksimum. Kinora pamięta głośność na następne filmy.

Język, jasność, wygaszacz, wersja i wylogowanie są w ustawieniach pod zębatką. Powyżej 100% podświetlenie jest na maksimum, a Kinora rozjaśnia dodatkowo obraz filmu. Działa tylko w Kinorze: po wyjściu wraca ta z ustawień konsoli.

## Aktualizacje

Przy uruchomieniu aplikacja sprawdza na GitHubie, czy jest nowsza wersja, i pokazuje okno. „Zaktualizuj” pobiera plik, podmienia go na karcie SD i uruchamia nową wersję. „Później” ucisza okno do następnego wydania; sprawdzić ręcznie można w ustawieniach, pozycją „Wersja”.

## Co odtwarza bez serwera

Konsola dekoduje film procesorem, więc oryginał idzie tylko do 1080p H.264 (8-bit) albo do 720p w innych kodekach. Większe pliki serwer przerabia na 720p H.264 (w Jellyfin musi być włączone transkodowanie).

Serwer po `https://` też działa: film przechodzi przez mały pośrednik w aplikacji (słucha tylko na samej konsoli), bo biblioteka wideo na Switcha nie obsługuje https.

## Budowanie i test

- `./build.sh 0.1.0` w obrazie `devkitpro/devkita64` tworzy `build/Kinora.nro` (robi to też GitHub Actions).
- Na komputerze (tylko do testów): `./build_pc.sh /tmp/kinora-pc && SDL_VIDEO_X11_FORCE_EGL=1 xvfb-run -a node test/run.js /tmp/kinora-pc`.

Wersja na prawdziwej konsoli nie była jeszcze sprawdzona.
