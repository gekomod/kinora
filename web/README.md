# Kinora w przeglądarce

Ta sama aplikacja co na telewizorach (`tizen/`), dopasowana do telefonu i komputera. Podaje ją [Kinora-Server](https://github.com/gekomod/kinora-server) pod adresem `http://IP_SERWERA:8787/app`.

- `web.js`: co przeglądarka zagra sama, HLS, „Wstecz”, dotyk i klawiatura. Reszta kodu pyta o to przez `WEB`; na telewizorach `WEB` jest puste.
- `web.css`: układ na telefon i na okno dowolnej wielkości. Piksele ze stylów telewizyjnych `build.js` zamienia na jednostkę `--u`.
- `vendor/`: [hls.js](https://github.com/video-dev/hls.js) 1.6.13 (Apache-2.0) dla przeglądarek bez wbudowanego HLS. Safari go nie używa.

## Budowanie

```bash
node web/build.js                                      # do web/dist
node web/build.js ../kinora-server/wwwroot/app 0.1.79  # do serwera
```

Zmiana w `tizen/` lub `web/` trafia do przeglądarki dopiero po drugim poleceniu i wydaniu serwera.

## Test

`node web/test/run.js film.mp4` przechodzi przez aplikację z udawanym serwerem, w rozmiarze komputera i telefonu. `ENGINE=webkit` sprawdza silnik Safari. Z `HLS=<katalog>` test sprawdza też film w kawałkach, jak z transkodowania. Wbudowany HLS ma tylko WebKit na macOS, dlatego tam działa na GitHubie. Prawdziwego iPhone'a test nie zastąpi.

## Klawisze

Strzałki i Enter jak na pilocie, Esc cofa, spacja zatrzymuje film, F włącza pełny ekran.
