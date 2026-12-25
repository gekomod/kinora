# Kinora dla Windows Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Klient Jellyfin na Windows z własnym instalatorem, wyglądający jak makiety w `windows/makiety`.

**Architecture:** Logika bez interfejsu w `Kinora.Core`, aplikacja WPF w `Kinora.App` (mpv w oknie potomnym, sterowanie w przezroczystym oknie nad nim), instalator `Kinora.Setup` z silnikiem oddzielonym od okien. Testy używają atrapy serwera działającej w procesie.

**Tech Stack:** C#, WPF, .NET 10 (win-x64, self-contained), .NET Framework 4.8 (instalator), libmpv, WebView2, xUnit, GitHub Actions.

**Spec:** `docs/superpowers/specs/2026-12-25-kinora-windows-design.md`

## Global Constraints

- Windows 10 (1903+) i 11, x64. Minimalne okno 900×480, menu zwinięte poniżej 1100.
- Zawsze `static=true`; nigdy transkodowanie. W TV na żywo tylko źródła z Direct Play/Direct Stream.
- Bez haseł, adresów serwerów, tokenów w repozytorium i logach. `windows/makiety/` w `.gitignore`.
- Dane w `%LOCALAPPDATA%\KINORA`, tokeny przez DPAPI. Pobrane domyślnie w `Wideo\KINORA`.
- Teksty polskie i angielskie; polskie brzmienie z makiet i `values-pl/strings.xml`.
- Instalator: `Kinora-Windows-Setup.exe`, domyślnie `C:\Program Files\KINORA`. Nie usuwa plików spoza własnej listy ani pobranych filmów.
- Wersja `0.1.N`, wydania z `gekomod/kinora`.

## Review Focus

- Serwer znika w trakcie filmu: czytelny błąd i zapisana pozycja, bez zawieszenia (Task 5).
- Tytuł ze znakami niedozwolonymi w nazwie pliku (`Alien: Romulus`, `CON`, kropka na końcu): pobranie działa (Task 3).
- Folder instalacji to `C:\`, folder z cudzymi plikami albo ścieżka względna: odinstalowanie nie rusza obcych danych (Task 7).
- Uszkodzony plik ustawień lub profili: aplikacja startuje, a zły plik zostaje jako kopia `.bad` (Task 2).
- Wygasły token (401): powrót do logowania tego profilu, a nie pusty ekran (Task 4).

---

### Task 1: Rozwiązanie, modele i klient API

**Files:** Create `windows/Kinora.slnx`, `windows/Directory.Build.props`, `windows/Kinora.Core/{Models,ServerAddress,JellyfinClient}.cs`, `windows/Kinora.Tests/{MockJellyfin,ModelTests,ClientTests}.cs`; Modify `.gitignore`.

**Interfaces – Produces:**
- `record Profile(string Server, string UserId, string UserName, string Token, string? ImageTag, string? Pin)` z `WithPin(string?)`, `PinMatches(string)`
- `Item`, `MediaSource`, `MediaStream`, `Person`, `ItemList` (pola jak w `Models.kt`) oraz `Item.Badges()`, `IsNew(DateTimeOffset)`, `WatchedPercent()`, `Format.Duration(long)`, `Format.Time(long)`
- `ServerAddress.Normalize(string) : string?`, `ServerAddress.Candidates(string) : IReadOnlyList<string>`
- `JellyfinClient(string server, Device device, string? token, string userId, HttpClient? http)` z metodami asynchronicznymi odpowiadającymi `Jellyfin.kt`, plus `PersonItems(id)`, `CanDownload()`, `Channels()`, `OpenChannel(id)`; błędy HTTP jako `HttpError.Code`
- `MockJellyfin.Start() : MockJellyfin { string Url; List<Report> Reports; bool Offline; string? VideoFile }`, dane jak w `tizen/test/mock.js`

- [ ] Testy: `Candidates("192.168.1.10")` zaczyna się od `http://192.168.1.10:8096`; `Candidates("filmy.pl")` = https, potem http; `Format.Duration` dla 92 min = `1 h 32 min`; `StreamUrl` zawiera `static=true`; logowanie złym hasłem daje `HttpError` 401; nagłówek nie zawiera znaków spoza ASCII; `Badges()` dla szerokości 3840, `HDR10Plus` i „Atmos” = `4K UHD`, `HDR10+`, `Dolby Atmos`
- [ ] `dotnet test windows/Kinora.Tests` – najpierw błąd, po implementacji PASS
- [ ] Commit

### Task 2: Profile, ustawienia, zwiastuny

**Files:** Create `windows/Kinora.Core/{ProfileStore,AppSettings,JsonFile,Trailers}.cs`, testy.

**Interfaces – Produces:** `JsonFile.Load<T>(path, fallback)`, `JsonFile.Save(path, value)` (zapis przez plik tymczasowy); `ProfileStore(string dir)` z `All/Save/Update/Remove/Client`; `AppSettings.Load(dir)`/`Save()` z `Audio, Subtitles, Autoplay, Fill, Language, DownloadDir, CheckUpdates, Volume, BellSeen` i `PlayerOptions()`; `Trailers.VideoId(url)`, `Trailers.Pick(page, titles)`, `Trailers.Find(client, item, lang)` → `Trailer(string? File, string? YouTube)?` w kolejności: serwer, metadane, wyszukiwanie.

- [ ] Testy: plik profili nie zawiera tokenu jawnym tekstem; uszkodzony JSON daje pustą listę i plik `.bad`; PIN zgodny i błędny; `VideoId("https://youtu.be/aqz-KE-bpKQ")`; `Pick` odrzuca wynik bez pełnego tytułu
- [ ] Implementacja, PASS, commit

### Task 3: Pobieranie, praca bez sieci, aktualizacje

**Files:** Create `windows/Kinora.Core/{Downloads,Updates}.cs`, testy.

**Interfaces – Produces:** `DownloadManager(string dataDir, Func<string> targetDir)` z `Add(client, profile, item)`, `Pause(id)`, `Resume(id)`, `Remove(id)`, `For(profile)`, `SavePosition(id, ticks)`, `SyncPositions(client)`, zdarzenie `Changed`; stany `Queued, Running, Paused, Done, Failed`; `DownloadManager.SafeName(string)`. `Updates.Check(HttpClient, int currentBuild)` → `Update(int Build, string Version, string Url, string Sha256)?`, `Updates.Download(update, dir, progress)`.

- [ ] Testy: przerwane pobieranie wznawia się przez `Range` i daje identyczny plik; serwer bez `Range` (200) zaczyna od zera; `SafeName("Alien: Romulus")`, `"CON"`, `"Film."` dają poprawne nazwy; brak miejsca daje `Failed` z powodem; `Remove` usuwa tylko pliki wpisu; `SyncPositions` nie nadpisuje nowszej pozycji serwera; aktualizacja z tym samym numerem to `null`; zła suma SHA-256 kasuje plik i zgłasza błąd
- [ ] Implementacja, PASS, commit

### Task 4: Aplikacja – wygląd, okno, logowanie, ekrany

**Files:** Create `windows/Kinora.App/` : `App.xaml(.cs)`, `MainWindow.xaml(.cs)` (ramka, menu), `Theme.xaml`, `Icons.xaml`, `Strings.cs`, `Fonts/`, `Controls/` (kafle, baner, zorza, obrazki z pamięcią podręczną), `Views/` (Profiles, Login, Pin, Home, Discover, Library, Search, Person, Detail, MyList, Downloads, LiveTv, Settings, Bell, Trailer).

**Interfaces – Produces:** `Session` (bieżący klient, profil, ustawienia, pobieranie), `Shell.Go(UserControl)`, `Shell.Back()`, `Shell.Play(Item, long startTicks)`; tryb testowy `--shot <ekran> <plik.png> --server <url>` zapisujący zrzut okna 1672×941.

- [ ] Kolory, odstępy i zaokrąglenia zmierzone z makiety; ekran startowy w jej układzie
- [ ] Test: każdy klucz `Strings` ma wersję polską i angielską; 401 prowadzi do logowania
- [ ] Wszystkie ekrany z listy; puste stany, błędy z „Spróbuj ponownie”
- [ ] Zrzuty wszystkich ekranów z atrapy, porównanie startu z makietą, także 900×480
- [ ] Commit

### Task 5: Odtwarzacz

**Files:** Create `windows/Kinora.App/Player/{Mpv,MpvHost,PlayerView,PlayerOverlay}.cs/.xaml`, `windows/libmpv.ps1`.

**Interfaces – Produces:** `Mpv` z `Load(url, start, auth, subtitles)`, `Position, Duration, Paused, Buffering, Tracks`, `Seek, Select, Volume, Mute, Fill`, zdarzeniami `Loaded, Finished, Failed`; opcje jak w `MpvPlayer.kt`, `vo=gpu-next`, `hwdec=auto-safe`, `target-colorspace-hint=yes`.

- [ ] `libmpv.ps1` pobiera `mpv-dev-x86_64-20261210-git-afd386480c.7z` (shinchiro) i sprawdza SHA-256 `9f7cb0c52e4e1297aa5ab2e33fe59273b81646a8d93b9361042d8d4c875d3af5`
- [ ] Testy na wygenerowanym pliku: ładuje się, pozycja rośnie, przewija, kończy zdarzeniem `Finished`; serwer przerwany w trakcie daje `Failed` w czasie do 40 s i zapamiętaną pozycję
- [ ] Zgłoszenia START/PROGRESS/STOP, następny odcinek, klawisze i chowanie paska po 3 s według projektu
- [ ] Zrzut ekranu z obrazem i sterowaniem, commit

### Task 6: Silnik instalatora

**Files:** Create `windows/Kinora.Setup/Engine/{InstallPath,Payload,Installer,Uninstaller,Shell,Registry}.cs`, testy (te same pliki kompilowane w `Kinora.Tests`).

**Interfaces – Produces:** `InstallPath.Resolve(string chosen) : PathResult { string? Path; string? Error }`; `Installer.Run(InstallOptions, IProgress<double>, CancellationToken)`; `Uninstaller.Run(string dir, bool removeSettings)`; lista plików w `install.json`.

- [ ] Testy na folderach tymczasowych i podmienionym rejestrze: nowa instalacja; aktualizacja usuwa stare pliki programu; błąd i anulowanie przywracają starą wersję; obcy folder dostaje podfolder `KINORA`; `C:\` i ścieżka względna; odinstalowanie zostawia obcy plik; wpis ZIP z `..` jest odrzucany; za mało miejsca
- [ ] Implementacja, PASS, commit

### Task 7: Okna instalatora

**Files:** Create `windows/Kinora.Setup/{App,SetupWindow,Uninstall}.xaml(.cs)`, `app.manifest` (requireAdministrator), `windows/build.ps1`.

**Interfaces – Consumes:** Task 6. **Produces:** `Kinora-Windows-Setup.exe`; parametry `/update`, `/uninstall`, `/silent`, `/dir=`, `/shot=`.

- [ ] Pięć kroków według makiety, ekran postępu, odinstalowanie; aplikacja uruchamiana bez uprawnień administratora przez Eksplorator
- [ ] `build.ps1 -Version 0.1.N`: publikacja aplikacji, libmpv, spakowanie, budowa instalatora
- [ ] Zrzuty pięciu kroków porównane z makietą; commit

### Task 8: Actions, wydania, dokumentacja

**Files:** Create `.github/workflows/windows.yml`, `windows/README.md`, `windows/LICENSES.md`; Modify `.github/workflows/build.yml`, `README.md`.

- [ ] `windows.yml` (wywoływany też z `build.yml`): testy, `build.ps1`, cicha instalacja, aktualizacja i odinstalowanie na maszynie Actions, brak pozostałości
- [ ] Wydanie w `build.yml` czeka na Windows i dołącza instalator oraz `windows.json` (`build`, `version`, `sha256`), gdzie `build` to liczba commitów zmieniających `windows/`
- [ ] Pełny przebieg testów, końcowa recenzja całej gałęzi, commit
