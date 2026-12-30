// Strona Kinory: wybór urządzenia i trzy języki. Bez ciasteczek i zewnętrznych skryptów.
(function () {
  var FILES = 'https://github.com/gekomod/kinora/releases/latest/download/';
  var ICON = {
    phone: '<rect x="7" y="2.5" width="10" height="19" rx="2"/><path d="M11 18.5h2"/>',
    tv: '<rect x="2.5" y="4" width="19" height="12.5" rx="1.5"/><path d="M7 20l1-3.5M17 20l-1-3.5"/>',
    pc: '<rect x="4.5" y="4.5" width="15" height="10.5" rx="1.2"/><path d="M2 18.5h20"/>',
    'switch': '<rect x="7" y="6" width="10" height="12"/><path d="M7 6H5a3 3 0 0 0-3 3v6a3 3 0 0 0 3 3h2M17 6h2a3 3 0 0 1 3 3v6a3 3 0 0 1-3 3h-2"/>'
  };
  // Kolejność i pliki; teksty są niżej, w trzech językach.
  var DEVICES = [
    { id: 'android', kind: 'phone', img: 'telefon', size: [760, 1600], files: ['kinora-arm64-v8a.apk', 'kinora-universal.apk'] },
    { id: 'ios', kind: 'phone', img: 'iphone', size: [760, 1649], files: ['Kinora-iOS.ipa'] },
    { id: 'androidtv', kind: 'tv', img: 'androidtv', files: ['kinora-arm64-v8a.apk', 'kinora-armeabi-v7a.apk'] },
    { id: 'samsung', kind: 'tv', img: 'tv-start', files: ['Kinora-Samsung-Tizen5.wgt', 'Kinora-Samsung-Tizen4.wgt'] },
    { id: 'lg', kind: 'tv', img: 'tv-rzad', files: ['Kinora-LG-webOS.ipk'] },
    { id: 'windows', kind: 'pc', img: 'windows', files: ['Kinora-Windows-Setup.exe'] },
    { id: 'switch', kind: 'switch', img: 'sw-start', size: [1280, 720], files: ['Kinora.nro'] }
  ];
  var A2S = '<a href="https://github.com/Apps2Samsung/Apps2Samsung">Apps2Samsung</a>';
  var DEV = '<a href="https://github.com/webosbrew/dev-manager-desktop">webOS Dev Manager</a>';
  var ALT = '<a href="https://altstore.io">AltStore</a>';
  var SIDE = '<a href="https://sideloadly.io">Sideloadly</a>';
  var GET = '<pre><code>curl -O https://raw.githubusercontent.com/gekomod/kinora-server/main/docker-compose.yml</code></pre>';
  var RUN = '<pre><code>docker compose up -d</code></pre>';
  var T = {
    pl: {
      title: 'Kinora: Jellyfin na telefon, iPada, telewizor, Windows i Switcha', skip: 'Przejdź do pobierania', device: 'Urządzenie',
      h1: 'Twoje filmy na każdym ekranie w domu',
      lead: 'Kinora to darmowa aplikacja do Twojego serwera: Jellyfin albo naszego Kinora-Server. Wybierz urządzenie, a pokażemy właściwy plik i instrukcję.',
      altScreen: 'Kinora na urządzeniu: {0}', altPlayer: 'Odtwarzacz Kinory z logo filmu, paskiem postępu oraz wyborem dźwięku i napisów',
      playH: 'Ten sam plik, który masz na serwerze',
      playP: 'Na Androidzie, iPhonie, iPadzie i Windows Kinora zawsze odtwarza oryginał. Telewizory Samsung i LG oraz Switch proszą serwer o przerobienie filmu tylko wtedy, gdy same nie dają rady.',
      srvNav: 'Serwer', srvH: 'Nie masz serwera? Weź nasz',
      srvP: 'Kinora-Server to nasz autorski serwer filmów i seriali. Jest darmowy, ma otwarty kod i nie potrzebuje Jellyfin.',
      srvGo: 'Kinora-Server na GitHubie', srvNote: 'Szukanie napisów w sieci i telewizja na żywo działają na razie tylko z Jellyfin.',
      srvSteps: ['Na komputerze z Dockerem pobierz plik ustawień:' + GET + '', 'Wpisz w nim foldery ze swoimi filmami i serialami, a potem uruchom serwer:' + RUN + '', 'Otwórz w przeglądarce http://IP_SERWERA:8787 i załóż konto administratora. Dodaj tam też swój darmowy klucz TMDB, żeby filmy miały opisy i okładki.', 'W Kinorze wpisz adres IP_SERWERA:8787 oraz login i hasło z panelu.'],
      srvCan: [['Panel w przeglądarce', 'Biblioteki, użytkownicy, urządzenia i kopie zapasowe w jednym miejscu.'], ['Nowe filmy pojawiają się same', 'Serwer zauważa nowe pliki i pobiera do nich opisy i okładki z TMDB.'], ['Osobny postęp dla każdego', 'Każdy użytkownik ma własne „Oglądaj dalej”, obejrzane i ulubione.'], ['Filmy, których ekran nie odtworzy', 'Serwer przerabia je w trakcie oglądania dla telewizorów Samsung i LG oraz Switcha.']],
      perfH: 'Lekki serwer na .NET 10 i SQLite', perfP: 'Gdy nikt nie ogląda, Kinora-Server zajmuje <strong>180 MB RAM</strong> i <strong>0,1% CPU</strong>. Działa w kontenerze Dockera (<code>ghcr.io/gekomod/kinora-server:latest</code>) na porcie <code>8787</code> i obsługuje aplikacje Kinora oraz protokół Jellyfin.',
      canH: 'Co znajdziesz w środku', demo: 'Filmy na zrzutach są wymyślone, a obrazki narysowane na potrzeby tej strony.', faqH: 'Pytania',
      legal: 'Kinora jest darmowa i ma otwarty kod na licencji GPL-3.0. Kinora i Kinora-Server nie są częścią projektu Jellyfin.', all: 'Wszystkie wydania', bug: 'Zgłoś błąd',
      devices: {
        android: { name: 'Telefon z Androidem', need: 'Android 8.0 lub nowszy', files: ['Pobierz na telefon', 'Plik, który działa na każdym Androidzie'], steps: ['Pobierz plik na telefonie i otwórz go.', 'Pozwól przeglądarce instalować aplikacje, gdy telefon o to zapyta.', 'Otwórz Kinorę i wpisz adres swojego serwera.'] },
        ios: { name: 'iPhone i iPad', need: 'iOS lub iPadOS 16 albo nowszy, do instalacji komputer', files: ['Pobierz na iPhone’a i iPada'], steps: ['Na komputerze pobierz plik i zainstaluj ' + ALT + ' albo ' + SIDE + '.', 'Podłącz iPhone’a lub iPada kablem, zaufaj komputerowi i wskaż w programie pobrany plik. Aplikację podpisze Twoje konto Apple.', 'W Ustawieniach włącz Prywatność i ochrona → Tryb dewelopera, a potem zaufaj swojemu kontu w Ogólne → VPN i zarządzanie urządzeniem.', 'Otwórz Kinorę, zgódź się na dostęp do sieci lokalnej i wpisz adres serwera.'], note: 'Z darmowym kontem Apple podpis działa 7 dni i trzeba go odnawiać. AltStore robi to sam, gdy urządzenie i komputer są w tej samej sieci. Ta wersja była dotąd sprawdzana tylko w symulatorze.' },
        androidtv: { name: 'Android TV', need: 'Android 8.0 lub nowszy', files: ['Pobierz na nowszy telewizor', 'Pobierz na starszy telewizor lub przystawkę'], steps: ['Przenieś plik na telewizor, na przykład na pendrivie.', 'Otwórz go w menedżerze plików i pozwól na instalację z nieznanych źródeł.', 'Otwórz Kinorę i wpisz pilotem adres serwera.'], note: 'Jeśli jeden plik się nie instaluje, spróbuj drugiego.' },
        samsung: { name: 'Samsung', need: 'Telewizory od 2018 roku', files: ['Pobierz na telewizor od 2019 roku', 'Pobierz na telewizor z 2018 roku'], steps: ['Na telewizorze otwórz Apps, wpisz 12345, włącz tryb dewelopera i podaj adres IP komputera.', 'Na komputerze zainstaluj ' + A2S + '.', 'Wybierz w nim pobrany plik Kinory i naciśnij Install. Za pierwszym razem zaloguj się kontem Samsung.'] },
        lg: { name: 'LG', need: 'Telewizory z webOS 3.0 lub nowszym, od 2016 roku', files: ['Pobierz na LG'], steps: ['Zainstaluj na telewizorze aplikację Developer Mode z LG Content Store, zaloguj się kontem LG Developer i włącz tryb.', 'Na komputerze uruchom ' + DEV + ' i dodaj telewizor.', 'Naciśnij Install i wskaż pobrany plik Kinory.'], note: 'Tryb dewelopera wygasa. Przedłużaj go w aplikacji Developer Mode, bo inaczej telewizor usunie Kinorę.' },
        windows: { name: 'Windows', need: 'Windows 10 (od wersji 1903) lub 11, 64-bitowy', files: ['Pobierz instalator'], steps: ['Uruchom pobrany instalator.', 'Jeśli Windows ostrzeże przed nieznanym wydawcą, wybierz „Więcej informacji”, a potem „Uruchom mimo to”. Instalator nie ma podpisu cyfrowego.', 'Otwórz Kinorę i wpisz adres serwera. O nowych wersjach powie Ci sama.'] },
        'switch': { name: 'Nintendo Switch', need: 'Konsola z Atmosphère', files: ['Pobierz na Switcha'], steps: ['Skopiuj plik do folderu /switch/ na karcie SD.', 'Uruchom dowolną grę, trzymając przycisk R. Otworzy się hbmenu.', 'Wybierz Kinorę. Nie uruchamiaj jej z Albumu, bo zabraknie jej pamięci na filmy.'], note: 'To pierwsza, prosta wersja i nie była jeszcze sprawdzona na prawdziwej konsoli. Przerabianie konsoli grozi blokadą konta Nintendo.' }
      },
      can: [['Profile „Kto ogląda?”', 'Każdy domownik ma własną listę i miejsce, w którym skończył. Na Androidzie, iPhonie, iPadzie, telewizorach i Windows.'], ['Kontynuuj oglądanie', 'Zaczynasz na telefonie, kończysz na telewizorze. Pozycję pamięta serwer.'], ['Dźwięk i napisy', 'Ścieżkę dźwiękową i napisy zmienisz w trakcie filmu.'], ['Pilot Magic', 'Na LG działa kursor i kółko, a po pasku filmu można klikać.'], ['Wygaszacz z Twoich filmów', 'Po dwóch minutach bezczynności pokazuje tła filmów i zegar. Nie włącza się, gdy coś oglądasz. Na iPhonie i iPadzie go nie ma.'], ['Trzy języki', 'Polski, angielski i niemiecki. W wersji na Windows polski i angielski.']],
      faq: [['Czy potrzebuję własnego serwera?', 'Tak. Kinora nie zawiera filmów. Łączy się z serwerem, na którym masz swoją kolekcję: Jellyfin albo <a href="#serwer">Kinora-Server</a>.'], ['Czy to kosztuje?', 'Nie. Aplikacja jest darmowa i ma otwarty kod.'], ['Czy działa na iPhonie i iPadzie?', 'Tak, od iOS i iPadOS 16. Nie ma jej w App Store, więc instaluje się ją z komputera. <a href="#ios">Zobacz kroki</a>.'], ['Dlaczego nie ma jej w sklepie Samsunga ani LG?', 'Na razie instaluje się ją przez tryb dewelopera. Kroki są przy każdym telewizorze.'], ['Coś nie działa. Co zrobić?', 'Napisz w <a href="https://github.com/gekomod/kinora/issues">zgłoszeniach na GitHubie</a>, na jakim urządzeniu i na którym ekranie. Zdjęcie bardzo pomaga.']]
    },
    en: {
      title: 'Kinora: Jellyfin for phone, iPad, TV, Windows and Switch', skip: 'Skip to downloads', device: 'Device',
      h1: 'Your films on every screen at home',
      lead: 'Kinora is a free app for your home server: Jellyfin or our own Kinora-Server. Pick a device to get the right file and instructions.',
      altScreen: 'Kinora on: {0}', altPlayer: 'The Kinora player with the film logo, progress bar, and audio and subtitle buttons',
      playH: 'The same file you keep on your server',
      playP: 'On Android, iPhone, iPad and Windows, Kinora always plays the original. Samsung and LG TVs and the Switch ask the server to convert a film only when they can’t play it themselves.',
      srvNav: 'Server', srvH: 'No server yet? Use ours',
      srvP: 'Kinora-Server is our own server for films and series. It is free, open source and doesn’t need Jellyfin.',
      srvGo: 'Kinora-Server on GitHub', srvNote: 'Online subtitle search and live TV only work with Jellyfin for now.',
      srvSteps: ['On a computer with Docker, download the settings file:' + GET + '', 'Enter the folders with your films and series in it, then start the server:' + RUN + '', 'Open http://SERVER_IP:8787 in a browser and create the administrator account. Add your free TMDB key there too, so films get descriptions and posters.', 'In Kinora, enter the address SERVER_IP:8787 and the user name and password from the panel.'],
      srvCan: [['A panel in your browser', 'Libraries, users, devices and backups in one place. The panel is in Polish.'], ['New films show up by themselves', 'The server notices new files and gets their descriptions and posters from TMDB.'], ['Separate progress for everyone', 'Each user has their own Continue watching, watched and favourites.'], ['Films your screen can’t play', 'The server converts them as you watch, for Samsung and LG TVs and the Switch.']],
      perfH: 'A light server on .NET 10 and SQLite', perfP: 'When nobody is watching, Kinora-Server uses <strong>180 MB of RAM</strong> and <strong>0.1% CPU</strong>. It runs in a Docker container (<code>ghcr.io/gekomod/kinora-server:latest</code>) on port <code>8787</code> and works with the Kinora apps and the Jellyfin protocol.',
      canH: 'What’s inside', demo: 'The films in the screenshots are made up and the pictures were drawn for this page. The app is shown in Polish.', faqH: 'Questions',
      legal: 'Kinora is free and open source under GPL-3.0. Kinora and Kinora-Server are not part of the Jellyfin project.', all: 'All releases', bug: 'Report a problem',
      devices: {
        android: { name: 'Android phone', need: 'Android 8.0 or newer', files: ['Download for phone', 'File that works on any Android'], steps: ['Download the file on your phone and open it.', 'Let your browser install apps when the phone asks.', 'Open Kinora and enter your server address.'] },
        ios: { name: 'iPhone and iPad', need: 'iOS or iPadOS 16 or newer, and a computer to install it', files: ['Download for iPhone and iPad'], steps: ['On your computer, download the file and install ' + ALT + ' or ' + SIDE + '.', 'Connect your iPhone or iPad with a cable, trust the computer and choose the downloaded file in the program. Your Apple account signs the app.', 'In Settings turn on Privacy & Security → Developer Mode, then trust your account under General → VPN & Device Management.', 'Open Kinora, allow access to the local network and enter your server address.'], note: 'With a free Apple account the signature lasts 7 days and has to be renewed. AltStore does it for you when the device and computer are on the same network. So far this version has only been tested in a simulator.' },
        androidtv: { name: 'Android TV', need: 'Android 8.0 or newer', files: ['Download for a newer TV', 'Download for an older TV or box'], steps: ['Copy the file to your TV, for example on a USB stick.', 'Open it in a file manager and allow installing from unknown sources.', 'Open Kinora and enter the server address with your remote.'], note: 'If one file won’t install, try the other.' },
        samsung: { name: 'Samsung', need: 'TVs from 2018 onwards', files: ['Download for TVs from 2019', 'Download for 2018 TVs'], steps: ['On the TV open Apps, type 12345, turn on developer mode and enter your computer’s IP address.', 'Install ' + A2S + ' on your computer.', 'Choose the downloaded Kinora file in it and press Install. The first time, sign in with a Samsung account.'] },
        lg: { name: 'LG', need: 'TVs with webOS 3.0 or newer, from 2016', files: ['Download for LG'], steps: ['Install the Developer Mode app from the LG Content Store, sign in with an LG Developer account and turn the mode on.', 'Open ' + DEV + ' on your computer and add the TV.', 'Press Install and choose the downloaded Kinora file.'], note: 'Developer mode expires. Extend it in the Developer Mode app, or the TV will remove Kinora.' },
        windows: { name: 'Windows', need: 'Windows 10 (version 1903 or later) or 11, 64-bit', files: ['Download installer'], steps: ['Run the downloaded installer.', 'If Windows warns about an unknown publisher, choose “More info”, then “Run anyway”. The installer is not digitally signed.', 'Open Kinora and enter your server address. It tells you about new versions itself.'] },
        'switch': { name: 'Nintendo Switch', need: 'Console running Atmosphère', files: ['Download for Switch'], steps: ['Copy the file to the /switch/ folder on your SD card.', 'Start any game while holding R. This opens hbmenu.', 'Choose Kinora. Don’t start it from the Album, or it won’t have enough memory for films.'], note: 'This is a first, simple version and hasn’t been tested on a real console yet. Modifying a console can get your Nintendo account banned.' }
      },
      can: [['“Who’s watching?” profiles', 'Everyone at home keeps their own list and place. On Android, iPhone, iPad, TVs and Windows.'], ['Continue watching', 'Start on your phone, finish on the TV. The server remembers where you stopped.'], ['Audio and subtitles', 'Change the audio track and subtitles while the film plays.'], ['Magic Remote', 'On LG the pointer and wheel work, and you can click along the progress bar.'], ['A screensaver of your films', 'After two idle minutes it shows film backdrops and a clock. It stays off while you watch. Not available on iPhone and iPad.'], ['Three languages', 'Polish, English and German. The Windows version has Polish and English.']],
      faq: [['Do I need my own server?', 'Yes. Kinora contains no films. It connects to the server that holds your collection: Jellyfin or <a href="#serwer">Kinora-Server</a>.'], ['Does it cost anything?', 'No. The app is free and open source.'], ['Is there an iPhone or iPad version?', 'Yes, for iOS and iPadOS 16 or newer. It isn’t in the App Store, so you install it from a computer. <a href="#ios">See the steps</a>.'], ['Why isn’t it in the Samsung or LG store?', 'For now you install it through developer mode. The steps are listed for each TV.'], ['Something doesn’t work. What now?', 'Tell us in <a href="https://github.com/gekomod/kinora/issues">GitHub issues</a> which device you use and which screen it happens on. A photo helps a lot.']]
    },
    de: {
      title: 'Kinora: Jellyfin für Handy, iPad, Fernseher, Windows und Switch', skip: 'Zum Download springen', device: 'Gerät',
      h1: 'Deine Filme auf jedem Bildschirm zu Hause',
      lead: 'Kinora ist eine kostenlose App für deinen Server: Jellyfin oder unser eigener Kinora-Server. Wähle dein Gerät und du bekommst die passende Datei samt Anleitung.',
      altScreen: 'Kinora auf: {0}', altPlayer: 'Der Kinora-Player mit Filmlogo, Fortschrittsbalken sowie Ton- und Untertitelauswahl',
      playH: 'Dieselbe Datei, die auf deinem Server liegt',
      playP: 'Auf Android, iPhone, iPad und Windows spielt Kinora immer das Original. Samsung- und LG-Fernseher sowie die Switch bitten den Server nur dann um eine Umwandlung, wenn sie den Film selbst nicht abspielen können.',
      srvNav: 'Server', srvH: 'Noch kein Server? Nimm unseren',
      srvP: 'Kinora-Server ist unser eigener Server für Filme und Serien. Er ist kostenlos, quelloffen und braucht kein Jellyfin.',
      srvGo: 'Kinora-Server auf GitHub', srvNote: 'Die Untertitelsuche im Internet und Live-TV funktionieren vorerst nur mit Jellyfin.',
      srvSteps: ['Lade auf einem Computer mit Docker die Einstellungsdatei herunter:' + GET + '', 'Trage darin die Ordner mit deinen Filmen und Serien ein und starte den Server:' + RUN + '', 'Öffne http://SERVER_IP:8787 im Browser und lege das Administratorkonto an. Trage dort auch deinen kostenlosen TMDB-Schlüssel ein, damit Filme Beschreibungen und Poster bekommen.', 'Gib in Kinora die Adresse SERVER_IP:8787 sowie Benutzername und Passwort aus dem Panel ein.'],
      srvCan: [['Ein Panel im Browser', 'Bibliotheken, Benutzer, Geräte und Sicherungen an einem Ort. Das Panel ist auf Polnisch.'], ['Neue Filme erscheinen von selbst', 'Der Server bemerkt neue Dateien und holt Beschreibungen und Poster von TMDB.'], ['Eigener Stand für alle', 'Jeder Benutzer hat sein eigenes „Weiterschauen“, Gesehenes und Favoriten.'], ['Filme, die dein Bildschirm nicht abspielt', 'Der Server wandelt sie beim Schauen um, für Samsung- und LG-Fernseher und die Switch.']],
      perfH: 'Ein schlanker Server mit .NET 10 und SQLite', perfP: 'Wenn niemand schaut, belegt Kinora-Server <strong>180 MB RAM</strong> und <strong>0,1 % CPU</strong>. Er läuft in einem Docker-Container (<code>ghcr.io/gekomod/kinora-server:latest</code>) auf Port <code>8787</code> und unterstützt die Kinora-Apps sowie das Jellyfin-Protokoll.',
      canH: 'Was drin ist', demo: 'Die Filme auf den Bildern sind erfunden und die Motive wurden für diese Seite gezeichnet. Die App ist auf Polnisch zu sehen.', faqH: 'Fragen',
      legal: 'Kinora ist kostenlos und quelloffen (GPL-3.0). Kinora und Kinora-Server gehören nicht zum Jellyfin-Projekt.', all: 'Alle Versionen', bug: 'Fehler melden',
      devices: {
        android: { name: 'Android-Handy', need: 'Android 8.0 oder neuer', files: ['Fürs Handy herunterladen', 'Datei für jedes Android-Gerät'], steps: ['Lade die Datei auf dem Handy herunter und öffne sie.', 'Erlaube deinem Browser, Apps zu installieren, wenn das Handy fragt.', 'Öffne Kinora und gib die Adresse deines Servers ein.'] },
        ios: { name: 'iPhone und iPad', need: 'iOS oder iPadOS 16 oder neuer, zur Installation ein Computer', files: ['Für iPhone und iPad herunterladen'], steps: ['Lade die Datei auf dem Computer herunter und installiere ' + ALT + ' oder ' + SIDE + '.', 'Schließe das iPhone oder iPad per Kabel an, vertraue dem Computer und wähle im Programm die heruntergeladene Datei. Signiert wird die App mit deinem Apple-Konto.', 'Schalte in den Einstellungen unter Datenschutz & Sicherheit den Entwicklermodus ein und vertraue danach deinem Konto unter Allgemein → VPN und Geräteverwaltung.', 'Öffne Kinora, erlaube den Zugriff auf das lokale Netzwerk und gib die Serveradresse ein.'], note: 'Mit einem kostenlosen Apple-Konto gilt die Signatur 7 Tage und muss dann erneuert werden. AltStore macht das von selbst, wenn Gerät und Computer im selben Netzwerk sind. Diese Version wurde bisher nur im Simulator getestet.' },
        androidtv: { name: 'Android TV', need: 'Android 8.0 oder neuer', files: ['Für neuere Fernseher herunterladen', 'Für ältere Fernseher oder Boxen'], steps: ['Übertrage die Datei auf den Fernseher, zum Beispiel per USB-Stick.', 'Öffne sie im Dateimanager und erlaube die Installation aus unbekannten Quellen.', 'Öffne Kinora und gib die Serveradresse mit der Fernbedienung ein.'], note: 'Lässt sich eine Datei nicht installieren, probiere die andere.' },
        samsung: { name: 'Samsung', need: 'Fernseher ab 2018', files: ['Für Fernseher ab 2019', 'Für Fernseher von 2018'], steps: ['Öffne am Fernseher Apps, tippe 12345 ein, schalte den Entwicklermodus ein und gib die IP-Adresse deines Computers an.', 'Installiere ' + A2S + ' auf dem Computer.', 'Wähle dort die heruntergeladene Kinora-Datei und drücke Install. Beim ersten Mal meldest du dich mit einem Samsung-Konto an.'] },
        lg: { name: 'LG', need: 'Fernseher mit webOS 3.0 oder neuer, ab 2016', files: ['Für LG herunterladen'], steps: ['Installiere die App Developer Mode aus dem LG Content Store, melde dich mit einem LG-Developer-Konto an und schalte den Modus ein.', 'Öffne ' + DEV + ' auf dem Computer und füge den Fernseher hinzu.', 'Drücke Install und wähle die heruntergeladene Kinora-Datei.'], note: 'Der Entwicklermodus läuft ab. Verlängere ihn in der App Developer Mode, sonst löscht der Fernseher Kinora.' },
        windows: { name: 'Windows', need: 'Windows 10 (ab Version 1903) oder 11, 64 Bit', files: ['Installer herunterladen'], steps: ['Starte den heruntergeladenen Installer.', 'Warnt Windows vor einem unbekannten Herausgeber, wähle „Weitere Informationen“ und dann „Trotzdem ausführen“. Der Installer ist nicht digital signiert.', 'Öffne Kinora und gib die Serveradresse ein. Neue Versionen meldet die App selbst.'] },
        'switch': { name: 'Nintendo Switch', need: 'Konsole mit Atmosphère', files: ['Für Switch herunterladen'], steps: ['Kopiere die Datei in den Ordner /switch/ auf der SD-Karte.', 'Starte ein beliebiges Spiel und halte dabei R gedrückt. So öffnet sich hbmenu.', 'Wähle Kinora. Starte es nicht über das Album, sonst reicht der Speicher nicht für Filme.'], note: 'Das ist eine erste, einfache Version, die noch nicht auf einer echten Konsole getestet wurde. Eine veränderte Konsole kann zur Sperre deines Nintendo-Kontos führen.' }
      },
      can: [['Profile „Wer schaut?“', 'Alle im Haushalt haben ihre eigene Liste und ihren eigenen Stand. Auf Android, iPhone, iPad, Fernsehern und Windows.'], ['Weiterschauen', 'Auf dem Handy anfangen, am Fernseher zu Ende schauen. Der Server merkt sich die Stelle.'], ['Ton und Untertitel', 'Tonspur und Untertitel wechselst du, während der Film läuft.'], ['Magic Remote', 'Auf LG funktionieren Zeiger und Rad, und du kannst in den Fortschrittsbalken klicken.'], ['Bildschirmschoner aus deinen Filmen', 'Nach zwei Minuten Pause zeigt er Filmhintergründe und die Uhrzeit. Beim Schauen bleibt er aus. Auf iPhone und iPad gibt es ihn nicht.'], ['Drei Sprachen', 'Polnisch, Englisch und Deutsch. Die Windows-Version gibt es auf Polnisch und Englisch.']],
      faq: [['Brauche ich einen eigenen Server?', 'Ja. Kinora enthält keine Filme. Die App verbindet sich mit dem Server, auf dem deine Sammlung liegt: Jellyfin oder <a href="#serwer">Kinora-Server</a>.'], ['Kostet das etwas?', 'Nein. Die App ist kostenlos und quelloffen.'], ['Gibt es eine Version für iPhone oder iPad?', 'Ja, ab iOS und iPadOS 16. Sie ist nicht im App Store und wird deshalb vom Computer aus installiert. <a href="#ios">Zu den Schritten</a>.'], ['Warum ist sie nicht im Samsung- oder LG-Store?', 'Im Moment wird sie über den Entwicklermodus installiert. Die Schritte stehen bei jedem Fernseher.'], ['Etwas funktioniert nicht. Was tun?', 'Schreib in den <a href="https://github.com/gekomod/kinora/issues">GitHub-Issues</a>, welches Gerät du nutzt und auf welchem Bildschirm es passiert. Ein Foto hilft sehr.']]
    }
  };

  var $ = function (id) { return document.getElementById(id); };
  var each = function (sel, fn) { Array.prototype.forEach.call(document.querySelectorAll(sel), fn); };
  var ua = navigator.userAgent;
  function remembered() { try { return localStorage.getItem('kinora-lang'); } catch (e) { return null; } }
  var lang = [new URLSearchParams(location.search).get('lang'), remembered(), (navigator.language || '').slice(0, 2), 'en'].filter(function (l) { return T[l]; })[0];
  function guess() {
    if (/Web0S|webOS/i.test(ua)) return 'lg';
    if (/Tizen/i.test(ua)) return 'samsung';
    // iPad przedstawia się jako Mac, ale ma ekran dotykowy.
    if (/iPhone|iPad|iPod/i.test(ua) || (/Macintosh/i.test(ua) && navigator.maxTouchPoints > 1)) return 'ios';
    if (/Nintendo/i.test(ua)) return 'switch';
    if (/Android/i.test(ua)) return /Mobile/i.test(ua) ? 'android' : /TV|AFT|BRAVIA/i.test(ua) ? 'androidtv' : 'android';
    if (/Windows/i.test(ua)) return 'windows';
    return 'samsung';
  }
  var ids = DEVICES.map(function (d) { return d.id; });
  var fromHash = function () { var h = location.hash.slice(1); return ids.indexOf(h) >= 0 ? h : null; };
  var current = fromHash() || guess();

  function items(list) { return list.map(function (s) { return '<li><span>' + s + '</span></li>'; }).join(''); }
  function show(id, focus) {
    current = id;
    var d = DEVICES[ids.indexOf(id)], t = T[lang].devices[id], src = 'img/' + d.img + '.webp', size = d.size || [1600, 900];
    each('#pick button', function (b) {
      var on = b.dataset.id === id;
      b.setAttribute('aria-checked', on); b.tabIndex = on ? 0 : -1;
      if (on && focus) b.focus();
      // Na telefonie lista przewija się w bok; pionowo strony nie ruszamy.
      if (on) $('pick').scrollLeft = b.offsetLeft - ($('pick').clientWidth - b.offsetWidth) / 2;
    });
    $('stage').dataset.kind = d.kind;
    var old = $('screen'), glow = document.querySelector('.glow');
    if (old.getAttribute('src') !== src) {
      [old, glow].forEach(function (img) { var n = img.cloneNode(); n.src = src; if (img === old) { n.width = size[0]; n.height = size[1]; } img.replaceWith(n); });
    }
    $('screen').alt = T[lang].altScreen.replace('{0}', t.name);
    $('dev-name').textContent = t.name;
    $('dev-need').textContent = t.need;
    $('files').innerHTML = d.files.map(function (f, i) { return '<a href="' + FILES + f + '">' + t.files[i] + '</a>'; }).join('');
    $('steps').innerHTML = items(t.steps);
    $('dev-note').textContent = t.note || '';
  }
  function speak(l) {
    lang = l;
    var t = T[l];
    document.documentElement.lang = l;
    document.title = t.title;
    each('[data-t]', function (e) { e.textContent = t[e.dataset.t]; });
    each('[data-html]', function (e) { e.innerHTML = t[e.dataset.html]; });
    each('[data-alt]', function (e) { e.alt = t[e.dataset.alt]; });
    each('[data-lang]', function (b) { b.setAttribute('aria-pressed', b.dataset.lang === l); });
    $('pick').setAttribute('aria-label', t.device);
    $('pick').innerHTML = DEVICES.map(function (d) { return '<button type="button" role="radio" data-id="' + d.id + '"><svg viewBox="0 0 24 24" aria-hidden="true">' + ICON[d.kind] + '</svg>' + t.devices[d.id].name + '</button>'; }).join('');
    var pairs = function (list) { return list.map(function (c) { return '<div><dt>' + c[0] + '</dt><dd>' + c[1] + '</dd></div>'; }).join(''); };
    $('can').innerHTML = pairs(t.can);
    $('srv-can').innerHTML = pairs(t.srvCan);
    $('srv-steps').innerHTML = items(t.srvSteps);
    $('faq').innerHTML = t.faq.map(function (q) { return '<details><summary>' + q[0] + '</summary><p>' + q[1] + '</p></details>'; }).join('');
    show(current);
  }
  function choose(id, focus) { show(id, focus); history.replaceState(null, '', '#' + id); }
  $('pick').addEventListener('click', function (e) { var b = e.target.closest('button'); if (b) choose(b.dataset.id); });
  $('pick').addEventListener('keydown', function (e) {
    var step = { ArrowDown: 1, ArrowRight: 1, ArrowUp: -1, ArrowLeft: -1 }[e.key];
    if (!step) return;
    e.preventDefault();
    choose(ids[(ids.indexOf(current) + step + ids.length) % ids.length], true);
  });
  each('[data-lang]', function (b) { b.addEventListener('click', function () { try { localStorage.setItem('kinora-lang', b.dataset.lang); } catch (e) { /* tryb prywatny */ } speak(b.dataset.lang); }); });
  window.addEventListener('hashchange', function () { var id = fromHash(); if (id) { show(id); $('pobierz').scrollIntoView(); } });
  speak(lang);
})();
