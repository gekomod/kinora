// Strona Kinory: wybór urządzenia i trzy języki. Bez ciasteczek i zewnętrznych skryptów.
(function () {
  var FILES = 'https://github.com/gekomod/kinora/releases/latest/download/';
  // Logotypy z Simple Icons (CC0); znaki towarowe należą do ich właścicieli.
  var LOGO = {
    'android': ['0 0 24 24', '<path d="M18.4395 5.5586c-.675 1.1664-1.352 2.3318-2.0274 3.498-.0366-.0155-.0742-.0286-.1113-.043-1.8249-.6957-3.484-.8-4.42-.787-1.8551.0185-3.3544.4643-4.2597.8203-.084-.1494-1.7526-3.021-2.0215-3.4864a1.1451 1.1451 0 0 0-.1406-.1914c-.3312-.364-.9054-.4859-1.379-.203-.475.282-.7136.9361-.3886 1.5019 1.9466 3.3696-.0966-.2158 1.9473 3.3593.0172.031-.4946.2642-1.3926 1.0177C2.8987 12.176.452 14.772 0 18.9902h24c-.119-1.1108-.3686-2.099-.7461-3.0683-.7438-1.9118-1.8435-3.2928-2.7402-4.1836a12.1048 12.1048 0 0 0-2.1309-1.6875c.6594-1.122 1.312-2.2559 1.9649-3.3848.2077-.3615.1886-.7956-.0079-1.1191a1.1001 1.1001 0 0 0-.8515-.5332c-.5225-.0536-.9392.3128-1.0488.5449zm-.0391 8.461c.3944.5926.324 1.3306-.1563 1.6503-.4799.3197-1.188.0985-1.582-.4941-.3944-.5927-.324-1.3307.1563-1.6504.4727-.315 1.1812-.1086 1.582.4941zM7.207 13.5273c.4803.3197.5506 1.0577.1563 1.6504-.394.5926-1.1038.8138-1.584.4941-.48-.3197-.5503-1.0577-.1563-1.6504.4008-.6021 1.1087-.8106 1.584-.4941z"/>'],
    'ios': ['0 0 24 24', '<path d="M12.152 6.896c-.948 0-2.415-1.078-3.96-1.04-2.04.027-3.91 1.183-4.961 3.014-2.117 3.675-.546 9.103 1.519 12.09 1.013 1.454 2.208 3.09 3.792 3.039 1.52-.065 2.09-.987 3.935-.987 1.831 0 2.35.987 3.96.948 1.637-.026 2.676-1.48 3.676-2.948 1.156-1.688 1.636-3.325 1.662-3.415-.039-.013-3.182-1.221-3.22-4.857-.026-3.04 2.48-4.494 2.597-4.559-1.429-2.09-3.623-2.324-4.39-2.376-2-.156-3.675 1.09-4.61 1.09zM15.53 3.83c.843-1.012 1.4-2.427 1.245-3.83-1.207.052-2.662.805-3.532 1.818-.78.896-1.454 2.338-1.273 3.714 1.338.104 2.715-.688 3.559-1.701"/>'],
    'androidtv': ['0 0 24 24', '<path fill="none" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round" stroke-linecap="round" d="M4 4h16a1.5 1.5 0 0 1 1.5 1.5V15a1.5 1.5 0 0 1-1.5 1.5H4A1.5 1.5 0 0 1 2.5 15V5.500A1.5 1.5 0 0 1 4 4zM7 20l1-3.500M17 20l-1-3.500"/><path transform="translate(6.6 4.700) scale(.45)" d="M18.4395 5.5586c-.675 1.1664-1.352 2.3318-2.0274 3.498-.0366-.0155-.0742-.0286-.1113-.043-1.8249-.6957-3.484-.8-4.42-.787-1.8551.0185-3.3544.4643-4.2597.8203-.084-.1494-1.7526-3.021-2.0215-3.4864a1.1451 1.1451 0 0 0-.1406-.1914c-.3312-.364-.9054-.4859-1.379-.203-.475.282-.7136.9361-.3886 1.5019 1.9466 3.3696-.0966-.2158 1.9473 3.3593.0172.031-.4946.2642-1.3926 1.0177C2.8987 12.176.452 14.772 0 18.9902h24c-.119-1.1108-.3686-2.099-.7461-3.0683-.7438-1.9118-1.8435-3.2928-2.7402-4.1836a12.1048 12.1048 0 0 0-2.1309-1.6875c.6594-1.122 1.312-2.2559 1.9649-3.3848.2077-.3615.1886-.7956-.0079-1.1191a1.1001 1.1001 0 0 0-.8515-.5332c-.5225-.0536-.9392.3128-1.0488.5449zm-.0391 8.461c.3944.5926.324 1.3306-.1563 1.6503-.4799.3197-1.188.0985-1.582-.4941-.3944-.5927-.324-1.3307.1563-1.6504.4727-.315 1.1812-.1086 1.582.4941zM7.207 13.5273c.4803.3197.5506 1.0577.1563 1.6504-.394.5926-1.1038.8138-1.584.4941-.48-.3197-.5503-1.0577-.1563-1.6504.4008-.6021 1.1087-.8106 1.584-.4941z"/>'],
    'samsung': ['0 9.700 24 4.600', '<path d="M19.8166 10.2808l.0459 2.6934h-.023l-.7793-2.6934h-1.2837v3.3925h.8481l-.0458-2.785h.023l.8366 2.785h1.2264v-3.3925zm-16.149 0l-.6418 3.427h.9284l.4699-3.1175h.0229l.4585 3.1174h.9169l-.6304-3.4269zm5.1805 0l-.424 2.6132h-.023l-.424-2.6132H6.5788l-.0688 3.427h.8596l.023-3.0832h.0114l.573 3.0831h.8711l.5731-3.083h.023l.0228 3.083h.8596l-.0802-3.4269zm-7.2664 2.4527c.0343.0802.0229.1949.0114.2522-.0229.1146-.1031.2292-.3324.2292-.2177 0-.3438-.126-.3438-.3095v-.3323H0v.2636c0 .7679.6074.9971 1.2493.9971.6189 0 1.1346-.2178 1.2149-.7794.0458-.298.0114-.4928 0-.5616-.1605-.722-1.467-.9283-1.5588-1.3295-.0114-.0688-.0114-.1375 0-.1834.023-.1146.1032-.2292.3095-.2292.2063 0 .321.126.321.3095v.2063h.8595v-.2407c0-.745-.6762-.8596-1.1576-.8596-.6074 0-1.1117.2063-1.2034.7564-.023.149-.0344.2866.0114.4585.1376.7106 1.364.9169 1.5358 1.3524m11.152 0c.0343.0803.0228.1834.0114.2522-.023.1146-.1032.2292-.3324.2292-.2178 0-.3438-.126-.3438-.3095v-.3323h-.917v.2636c0 .7564.596.9857 1.2379.9857.6189 0 1.1232-.2063 1.2034-.7794.0459-.298.0115-.4814 0-.5616-.1375-.7106-1.4327-.9284-1.5243-1.318-.0115-.0688-.0115-.1376 0-.1835.0229-.1146.1031-.2292.3094-.2292.1948 0 .321.126.321.3095v.2063h.848v-.2407c0-.745-.6647-.8596-1.146-.8596-.6075 0-1.1004.1948-1.192.7564-.023.149-.023.2866.0114.4585.1376.7106 1.341.9054 1.513 1.3524m2.8882.4585c.2407 0 .3094-.1605.3323-.2522.0115-.0343.0115-.0917.0115-.126v-2.533h.871v2.4642c0 .0688 0 .1948-.0114.2292-.0573.6419-.5616.8482-1.192.8482-.6303 0-1.1346-.2063-1.192-.8482 0-.0344-.0114-.1604-.0114-.2292v-2.4642h.871v2.533c0 .0458 0 .0916.0115.126 0 .0917.0688.2522.3095.2522m7.1518-.0344c.2522 0 .3324-.1605.3553-.2522.0115-.0343.0115-.0917.0115-.126v-.4929h-.3553v-.5043H24v.917c0 .0687 0 .1145-.0115.2292-.0573.6303-.596.8481-1.2034.8481-.6075 0-1.1461-.2178-1.2034-.8481-.0115-.1147-.0115-.1605-.0115-.2293v-1.444c0-.0574.0115-.172.0115-.2293.0802-.6419.596-.8482 1.2034-.8482s1.1347.2063 1.2034.8482c.0115.1031.0115.2292.0115.2292v.1146h-.8596v-.1948s0-.0803-.0115-.1261c-.0114-.0802-.0802-.2521-.3438-.2521-.2521 0-.321.1604-.3438.2521-.0115.0458-.0115.1032-.0115.1605v1.5702c0 .0458 0 .0916.0115.126 0 .0917.0917.2522.3323.2522"/>'],
    'lg': ['0 6 24 12', '<path d="M14.522 14.078h3.27v1.33h-4.847v-6.83h1.577v5.5zm6.74-1.274h1.284v1.195c-.236.09-.698.18-1.137.18-1.42 0-1.893-.721-1.893-2.186 0-1.398.45-2.221 1.869-2.221.791 0 1.24.248 1.612.722l.982-.903c-.6-.855-1.646-1.114-2.629-1.114-2.208 0-3.368 1.205-3.368 3.504 0 2.288 1.047 3.528 3.358 3.528 1.06 0 2.096-.27 2.66-.665V11.53h-2.739v1.274zM5.291 6.709a5.29 5.29 0 1 1 0 10.582 5.291 5.291 0 1 1 0-10.582m3.16 8.457a4.445 4.445 0 0 0 1.31-3.161v-.242l-.22.001H6.596v.494h2.662l-.001.015a3.985 3.985 0 0 1-3.965 3.708 3.95 3.95 0 0 1-2.811-1.165 3.952 3.952 0 0 1-1.164-2.811c0-1.061.414-2.059 1.164-2.81a3.951 3.951 0 0 1 2.81-1.164l.252.003v-.495l-.251-.003a4.475 4.475 0 0 0-4.47 4.469c0 1.194.465 2.316 1.309 3.161a4.444 4.444 0 0 0 3.16 1.31 4.444 4.444 0 0 0 3.162-1.31m-2.91-1.297V9.644H5.04v4.72h1.556v-.495H5.543zm-1.265-3.552a.676.676 0 1 0-.675.674.676.676 0 0 0 .675-.674"/>'],
    'windows': ['0 0 24 24', '<path d="M0,0H11.377V11.372H0ZM12.623,0H24V11.372H12.623ZM0,12.623H11.377V24H0Zm12.623,0H24V24H12.623"/>'],
    'switch': ['0 0 24 24', '<path d="M14.176 24h3.674c3.376 0 6.15-2.774 6.15-6.15V6.15C24 2.775 21.226 0 17.85 0H14.1c-.074 0-.15.074-.15.15v23.7c-.001.076.075.15.226.15zm4.574-13.199c1.351 0 2.399 1.125 2.399 2.398 0 1.352-1.125 2.4-2.399 2.4-1.35 0-2.4-1.049-2.4-2.4-.075-1.349 1.05-2.398 2.4-2.398zM11.4 0H6.15C2.775 0 0 2.775 0 6.15v11.7C0 21.226 2.775 24 6.15 24h5.25c.074 0 .15-.074.15-.149V.15c.001-.076-.075-.15-.15-.15zM9.676 22.051H6.15c-2.326 0-4.201-1.875-4.201-4.201V6.15c0-2.326 1.875-4.201 4.201-4.201H9.6l.076 20.102zM3.75 7.199c0 1.275.975 2.25 2.25 2.25s2.25-.975 2.25-2.25c0-1.273-.975-2.25-2.25-2.25s-2.25.977-2.25 2.25z"/>']
  };
  // Kolejność i pliki; teksty są niżej, w trzech językach.
  var DEVICES = [
    { id: 'android', kind: 'phone', img: 'telefon', size: [760, 1600], files: ['kinora-arm64-v8a.apk', 'kinora-universal.apk'] },
    { id: 'ios', kind: 'phone', img: 'iphone', size: [760, 1649], files: ['Kinora-iOS.ipa'] },
    { id: 'androidtv', kind: 'tv', img: 'androidtv', files: ['kinora-arm64-v8a.apk', 'kinora-armeabi-v7a.apk', 'kinora-armeabi-v7a-android7.apk'] },
    { id: 'samsung', kind: 'tv', img: 'tv-start', files: ['Kinora-Samsung-Tizen5.wgt', 'Kinora-Samsung-Tizen4.wgt'] },
    { id: 'lg', kind: 'tv', img: 'tv-rzad', files: ['Kinora-LG-webOS.ipk'] },
    { id: 'windows', kind: 'pc', img: 'windows', files: ['Kinora-Windows-Setup.exe'] },
    { id: 'switch', kind: 'switch', img: 'sw-start', size: [1280, 720], files: ['Kinora.nro'] }
  ];
  var A2S = '<a href="https://github.com/Apps2Samsung/Apps2Samsung">Apps2Samsung</a>';
  var DEV = '<a href="https://github.com/webosbrew/dev-manager-desktop">webOS Dev Manager</a>';
  var ALT = '<a href="https://altstore.io">AltStore</a>';
  var SIDE = '<a href="https://sideloadly.io">Sideloadly</a>';
  var T = {
    pl: {
      title: 'Kinora: Jellyfin na telefon, iPada, telewizor, Windows i Switcha', skip: 'Przejdź do pobierania', device: 'Urządzenie',
      h1: 'Twoje filmy na każdym ekranie w domu',
      lead: 'Kinora to darmowa aplikacja do Twojego serwera: Jellyfin albo naszego Kinora-Server. Wybierz urządzenie, a pokażemy właściwy plik i instrukcję.',
      altScreen: 'Kinora na urządzeniu: {0}', altPlayer: 'Odtwarzacz Kinory z logo filmu, paskiem postępu oraz wyborem dźwięku i napisów',
      playH: 'Ten sam plik, który masz na serwerze',
      playP: 'Na Androidzie, iPhonie, iPadzie i Windows Kinora zawsze odtwarza oryginał. Telewizory Samsung i LG oraz Switch proszą serwer o przerobienie filmu tylko wtedy, gdy same nie dają rady.',
      srvNav: 'Serwer', srvH: 'Nie masz serwera? Weź nasz',
      srvP: 'Kinora-Server to nasz autorski serwer filmów i seriali. Jest darmowy, ma otwarty kod i nie potrzebuje Jellyfin. Gdy nikt nie ogląda, zajmuje 180 MB RAM i 0,1% CPU.', srvGo: 'Poznaj Kinora-Server',
      canH: 'Co znajdziesz w środku', demo: 'Filmy na zrzutach są wymyślone, a obrazki narysowane na potrzeby tej strony.', faqH: 'Pytania',
      legal: 'Kinora jest darmowa i ma otwarty kod na licencji GPL-3.0. Kinora i Kinora-Server nie są częścią projektu Jellyfin. Logo i nazwy urządzeń należą do ich właścicieli i tylko pokazują, na czym działa Kinora. Te firmy nie są z nią związane.', all: 'Wszystkie wydania', bug: 'Zgłoś błąd',
      devices: {
        android: { name: 'Telefon z Androidem', need: 'Android 8.0 lub nowszy', files: ['Pobierz na telefon', 'Plik, który działa na każdym Androidzie'], steps: ['Pobierz plik na telefonie i otwórz go.', 'Pozwól przeglądarce instalować aplikacje, gdy telefon o to zapyta.', 'Otwórz Kinorę i wpisz adres swojego serwera.'] },
        ios: { name: 'iPhone i iPad', need: 'iOS lub iPadOS 16 albo nowszy, do instalacji komputer', files: ['Pobierz na iPhone’a i iPada'], steps: ['Na komputerze pobierz plik i zainstaluj ' + ALT + ' albo ' + SIDE + '.', 'Podłącz iPhone’a lub iPada kablem, zaufaj komputerowi i wskaż w programie pobrany plik. Aplikację podpisze Twoje konto Apple.', 'W Ustawieniach włącz Prywatność i ochrona → Tryb dewelopera, a potem zaufaj swojemu kontu w Ogólne → VPN i zarządzanie urządzeniem.', 'Otwórz Kinorę, zgódź się na dostęp do sieci lokalnej i wpisz adres serwera.'], note: 'Z darmowym kontem Apple podpis działa 7 dni i trzeba go odnawiać. AltStore robi to sam, gdy urządzenie i komputer są w tej samej sieci. Ta wersja była dotąd sprawdzana tylko w symulatorze.' },
        androidtv: { name: 'Android TV', need: 'Android 7.0 lub nowszy', files: ['Pobierz na nowszy telewizor', 'Pobierz na starszy telewizor lub przystawkę', 'Pobierz na telewizor z Androidem 7'], steps: ['Przenieś plik na telewizor, na przykład na pendrivie.', 'Otwórz go w menedżerze plików i pozwól na instalację z nieznanych źródeł.', 'Otwórz Kinorę i wpisz pilotem adres serwera.'], note: 'Jeśli plik się nie instaluje, spróbuj innego. Błąd analizowania zwykle oznacza Androida 7, na przykład w Sony Bravia z 2015 roku. Wersję sprawdzisz w ustawieniach telewizora, w Informacjach.' },
        samsung: { name: 'Samsung', need: 'Telewizory od 2018 roku', files: ['Pobierz na telewizor od 2019 roku', 'Pobierz na telewizor z 2018 roku'], steps: ['Na telewizorze otwórz Apps, wpisz 12345, włącz tryb dewelopera i podaj adres IP komputera.', 'Na komputerze zainstaluj ' + A2S + '.', 'Wybierz w nim pobrany plik Kinory i naciśnij Install. Za pierwszym razem zaloguj się kontem Samsung.'] },
        lg: { name: 'LG', need: 'Telewizory z webOS 3.0 lub nowszym, od 2016 roku', files: ['Pobierz na LG'], steps: ['Zainstaluj na telewizorze aplikację Developer Mode z LG Content Store, zaloguj się kontem LG Developer i włącz tryb.', 'Na komputerze uruchom ' + DEV + ' i dodaj telewizor.', 'Naciśnij Install i wskaż pobrany plik Kinory.'], note: 'Tryb dewelopera wygasa. Przedłużaj go w aplikacji Developer Mode, bo inaczej telewizor usunie Kinorę.' },
        windows: { name: 'Windows', need: 'Windows 10 (od wersji 1903) lub 11, 64-bitowy', files: ['Pobierz instalator'], steps: ['Uruchom pobrany instalator.', 'Jeśli Windows ostrzeże przed nieznanym wydawcą, wybierz „Więcej informacji”, a potem „Uruchom mimo to”. Instalator nie ma podpisu cyfrowego.', 'Otwórz Kinorę i wpisz adres serwera. O nowych wersjach powie Ci sama.'] },
        'switch': { name: 'Nintendo Switch', need: 'Konsola z Atmosphère', files: ['Pobierz na Switcha'], steps: ['Skopiuj plik do folderu /switch/ na karcie SD.', 'Uruchom dowolną grę, trzymając przycisk R. Otworzy się hbmenu.', 'Wybierz Kinorę. Nie uruchamiaj jej z Albumu, bo zabraknie jej pamięci na filmy.'], note: 'To pierwsza, prosta wersja i nie była jeszcze sprawdzona na prawdziwej konsoli. Przerabianie konsoli grozi blokadą konta Nintendo.' }
      },
      can: [['Profile „Kto ogląda?”', 'Każdy domownik ma własną listę i miejsce, w którym skończył. Na Androidzie, iPhonie, iPadzie, telewizorach i Windows.'], ['Kontynuuj oglądanie', 'Zaczynasz na telefonie, kończysz na telewizorze. Pozycję pamięta serwer.'], ['Dźwięk i napisy', 'Ścieżkę dźwiękową i napisy zmienisz w trakcie filmu.'], ['Pilot Magic', 'Na LG działa kursor i kółko, a po pasku filmu można klikać.'], ['Wygaszacz z Twoich filmów', 'Po dwóch minutach bezczynności pokazuje tła filmów i zegar. Nie włącza się, gdy coś oglądasz. Na iPhonie i iPadzie go nie ma.'], ['Trzy języki', 'Polski, angielski i niemiecki. W wersji na Windows polski i angielski.']],
      faq: [['Czy potrzebuję własnego serwera?', 'Tak. Kinora nie zawiera filmów. Łączy się z serwerem, na którym masz swoją kolekcję: Jellyfin albo <a href="serwer.html">Kinora-Server</a>.'], ['Czy to kosztuje?', 'Nie. Aplikacja jest darmowa i ma otwarty kod.'], ['Czy działa na iPhonie i iPadzie?', 'Tak, od iOS i iPadOS 16. Nie ma jej w App Store, więc instaluje się ją z komputera. <a href="#ios">Zobacz kroki</a>.'], ['Dlaczego nie ma jej w sklepie Samsunga ani LG?', 'Na razie instaluje się ją przez tryb dewelopera. Kroki są przy każdym telewizorze.'], ['Coś nie działa. Co zrobić?', 'Napisz w <a href="https://github.com/gekomod/kinora/issues">zgłoszeniach na GitHubie</a>, na jakim urządzeniu i na którym ekranie. Zdjęcie bardzo pomaga.']]
    },
    en: {
      title: 'Kinora: Jellyfin for phone, iPad, TV, Windows and Switch', skip: 'Skip to downloads', device: 'Device',
      h1: 'Your films on every screen at home',
      lead: 'Kinora is a free app for your home server: Jellyfin or our own Kinora-Server. Pick a device to get the right file and instructions.',
      altScreen: 'Kinora on: {0}', altPlayer: 'The Kinora player with the film logo, progress bar, and audio and subtitle buttons',
      playH: 'The same file you keep on your server',
      playP: 'On Android, iPhone, iPad and Windows, Kinora always plays the original. Samsung and LG TVs and the Switch ask the server to convert a film only when they can’t play it themselves.',
      srvNav: 'Server', srvH: 'No server yet? Use ours',
      srvP: 'Kinora-Server is our own server for films and series. It is free, open source and doesn’t need Jellyfin. When nobody is watching, it uses 180 MB of RAM and 0.1% CPU.', srvGo: 'See Kinora-Server',
      canH: 'What’s inside', demo: 'The films in the screenshots are made up and the pictures were drawn for this page. The app is shown in Polish.', faqH: 'Questions',
      legal: 'Kinora is free and open source under GPL-3.0. Kinora and Kinora-Server are not part of the Jellyfin project. Device names and logos belong to their owners and only show what Kinora runs on. Those companies are not affiliated with it.', all: 'All releases', bug: 'Report a problem',
      devices: {
        android: { name: 'Android phone', need: 'Android 8.0 or newer', files: ['Download for phone', 'File that works on any Android'], steps: ['Download the file on your phone and open it.', 'Let your browser install apps when the phone asks.', 'Open Kinora and enter your server address.'] },
        ios: { name: 'iPhone and iPad', need: 'iOS or iPadOS 16 or newer, and a computer to install it', files: ['Download for iPhone and iPad'], steps: ['On your computer, download the file and install ' + ALT + ' or ' + SIDE + '.', 'Connect your iPhone or iPad with a cable, trust the computer and choose the downloaded file in the program. Your Apple account signs the app.', 'In Settings turn on Privacy & Security → Developer Mode, then trust your account under General → VPN & Device Management.', 'Open Kinora, allow access to the local network and enter your server address.'], note: 'With a free Apple account the signature lasts 7 days and has to be renewed. AltStore does it for you when the device and computer are on the same network. So far this version has only been tested in a simulator.' },
        androidtv: { name: 'Android TV', need: 'Android 7.0 or newer', files: ['Download for a newer TV', 'Download for an older TV or box', 'Download for a TV with Android 7'], steps: ['Copy the file to your TV, for example on a USB stick.', 'Open it in a file manager and allow installing from unknown sources.', 'Open Kinora and enter the server address with your remote.'], note: 'If a file won’t install, try another one. A parsing error usually means Android 7, for example on a 2015 Sony Bravia. You can check the version in the TV settings, under About.' },
        samsung: { name: 'Samsung', need: 'TVs from 2018 onwards', files: ['Download for TVs from 2019', 'Download for 2018 TVs'], steps: ['On the TV open Apps, type 12345, turn on developer mode and enter your computer’s IP address.', 'Install ' + A2S + ' on your computer.', 'Choose the downloaded Kinora file in it and press Install. The first time, sign in with a Samsung account.'] },
        lg: { name: 'LG', need: 'TVs with webOS 3.0 or newer, from 2016', files: ['Download for LG'], steps: ['Install the Developer Mode app from the LG Content Store, sign in with an LG Developer account and turn the mode on.', 'Open ' + DEV + ' on your computer and add the TV.', 'Press Install and choose the downloaded Kinora file.'], note: 'Developer mode expires. Extend it in the Developer Mode app, or the TV will remove Kinora.' },
        windows: { name: 'Windows', need: 'Windows 10 (version 1903 or later) or 11, 64-bit', files: ['Download installer'], steps: ['Run the downloaded installer.', 'If Windows warns about an unknown publisher, choose “More info”, then “Run anyway”. The installer is not digitally signed.', 'Open Kinora and enter your server address. It tells you about new versions itself.'] },
        'switch': { name: 'Nintendo Switch', need: 'Console running Atmosphère', files: ['Download for Switch'], steps: ['Copy the file to the /switch/ folder on your SD card.', 'Start any game while holding R. This opens hbmenu.', 'Choose Kinora. Don’t start it from the Album, or it won’t have enough memory for films.'], note: 'This is a first, simple version and hasn’t been tested on a real console yet. Modifying a console can get your Nintendo account banned.' }
      },
      can: [['“Who’s watching?” profiles', 'Everyone at home keeps their own list and place. On Android, iPhone, iPad, TVs and Windows.'], ['Continue watching', 'Start on your phone, finish on the TV. The server remembers where you stopped.'], ['Audio and subtitles', 'Change the audio track and subtitles while the film plays.'], ['Magic Remote', 'On LG the pointer and wheel work, and you can click along the progress bar.'], ['A screensaver of your films', 'After two idle minutes it shows film backdrops and a clock. It stays off while you watch. Not available on iPhone and iPad.'], ['Three languages', 'Polish, English and German. The Windows version has Polish and English.']],
      faq: [['Do I need my own server?', 'Yes. Kinora contains no films. It connects to the server that holds your collection: Jellyfin or <a href="serwer.html">Kinora-Server</a>.'], ['Does it cost anything?', 'No. The app is free and open source.'], ['Is there an iPhone or iPad version?', 'Yes, for iOS and iPadOS 16 or newer. It isn’t in the App Store, so you install it from a computer. <a href="#ios">See the steps</a>.'], ['Why isn’t it in the Samsung or LG store?', 'For now you install it through developer mode. The steps are listed for each TV.'], ['Something doesn’t work. What now?', 'Tell us in <a href="https://github.com/gekomod/kinora/issues">GitHub issues</a> which device you use and which screen it happens on. A photo helps a lot.']]
    },
    de: {
      title: 'Kinora: Jellyfin für Handy, iPad, Fernseher, Windows und Switch', skip: 'Zum Download springen', device: 'Gerät',
      h1: 'Deine Filme auf jedem Bildschirm zu Hause',
      lead: 'Kinora ist eine kostenlose App für deinen Server: Jellyfin oder unser eigener Kinora-Server. Wähle dein Gerät und du bekommst die passende Datei samt Anleitung.',
      altScreen: 'Kinora auf: {0}', altPlayer: 'Der Kinora-Player mit Filmlogo, Fortschrittsbalken sowie Ton- und Untertitelauswahl',
      playH: 'Dieselbe Datei, die auf deinem Server liegt',
      playP: 'Auf Android, iPhone, iPad und Windows spielt Kinora immer das Original. Samsung- und LG-Fernseher sowie die Switch bitten den Server nur dann um eine Umwandlung, wenn sie den Film selbst nicht abspielen können.',
      srvNav: 'Server', srvH: 'Noch kein Server? Nimm unseren',
      srvP: 'Kinora-Server ist unser eigener Server für Filme und Serien. Er ist kostenlos, quelloffen und braucht kein Jellyfin. Wenn niemand schaut, belegt er 180 MB RAM und 0,1 % CPU.', srvGo: 'Kinora-Server ansehen',
      canH: 'Was drin ist', demo: 'Die Filme auf den Bildern sind erfunden und die Motive wurden für diese Seite gezeichnet. Die App ist auf Polnisch zu sehen.', faqH: 'Fragen',
      legal: 'Kinora ist kostenlos und quelloffen (GPL-3.0). Kinora und Kinora-Server gehören nicht zum Jellyfin-Projekt. Gerätenamen und Logos gehören ihren Inhabern und zeigen nur, worauf Kinora läuft. Diese Firmen stehen in keiner Verbindung zu Kinora.', all: 'Alle Versionen', bug: 'Fehler melden',
      devices: {
        android: { name: 'Android-Handy', need: 'Android 8.0 oder neuer', files: ['Fürs Handy herunterladen', 'Datei für jedes Android-Gerät'], steps: ['Lade die Datei auf dem Handy herunter und öffne sie.', 'Erlaube deinem Browser, Apps zu installieren, wenn das Handy fragt.', 'Öffne Kinora und gib die Adresse deines Servers ein.'] },
        ios: { name: 'iPhone und iPad', need: 'iOS oder iPadOS 16 oder neuer, zur Installation ein Computer', files: ['Für iPhone und iPad herunterladen'], steps: ['Lade die Datei auf dem Computer herunter und installiere ' + ALT + ' oder ' + SIDE + '.', 'Schließe das iPhone oder iPad per Kabel an, vertraue dem Computer und wähle im Programm die heruntergeladene Datei. Signiert wird die App mit deinem Apple-Konto.', 'Schalte in den Einstellungen unter Datenschutz & Sicherheit den Entwicklermodus ein und vertraue danach deinem Konto unter Allgemein → VPN und Geräteverwaltung.', 'Öffne Kinora, erlaube den Zugriff auf das lokale Netzwerk und gib die Serveradresse ein.'], note: 'Mit einem kostenlosen Apple-Konto gilt die Signatur 7 Tage und muss dann erneuert werden. AltStore macht das von selbst, wenn Gerät und Computer im selben Netzwerk sind. Diese Version wurde bisher nur im Simulator getestet.' },
        androidtv: { name: 'Android TV', need: 'Android 7.0 oder neuer', files: ['Für neuere Fernseher herunterladen', 'Für ältere Fernseher oder Boxen', 'Für Fernseher mit Android 7'], steps: ['Übertrage die Datei auf den Fernseher, zum Beispiel per USB-Stick.', 'Öffne sie im Dateimanager und erlaube die Installation aus unbekannten Quellen.', 'Öffne Kinora und gib die Serveradresse mit der Fernbedienung ein.'], note: 'Lässt sich eine Datei nicht installieren, probiere eine andere. Ein Parsing-Fehler bedeutet meist Android 7, zum Beispiel bei einem Sony Bravia von 2015. Die Version steht in den Einstellungen des Fernsehers unter Info.' },
        samsung: { name: 'Samsung', need: 'Fernseher ab 2018', files: ['Für Fernseher ab 2019', 'Für Fernseher von 2018'], steps: ['Öffne am Fernseher Apps, tippe 12345 ein, schalte den Entwicklermodus ein und gib die IP-Adresse deines Computers an.', 'Installiere ' + A2S + ' auf dem Computer.', 'Wähle dort die heruntergeladene Kinora-Datei und drücke Install. Beim ersten Mal meldest du dich mit einem Samsung-Konto an.'] },
        lg: { name: 'LG', need: 'Fernseher mit webOS 3.0 oder neuer, ab 2016', files: ['Für LG herunterladen'], steps: ['Installiere die App Developer Mode aus dem LG Content Store, melde dich mit einem LG-Developer-Konto an und schalte den Modus ein.', 'Öffne ' + DEV + ' auf dem Computer und füge den Fernseher hinzu.', 'Drücke Install und wähle die heruntergeladene Kinora-Datei.'], note: 'Der Entwicklermodus läuft ab. Verlängere ihn in der App Developer Mode, sonst löscht der Fernseher Kinora.' },
        windows: { name: 'Windows', need: 'Windows 10 (ab Version 1903) oder 11, 64 Bit', files: ['Installer herunterladen'], steps: ['Starte den heruntergeladenen Installer.', 'Warnt Windows vor einem unbekannten Herausgeber, wähle „Weitere Informationen“ und dann „Trotzdem ausführen“. Der Installer ist nicht digital signiert.', 'Öffne Kinora und gib die Serveradresse ein. Neue Versionen meldet die App selbst.'] },
        'switch': { name: 'Nintendo Switch', need: 'Konsole mit Atmosphère', files: ['Für Switch herunterladen'], steps: ['Kopiere die Datei in den Ordner /switch/ auf der SD-Karte.', 'Starte ein beliebiges Spiel und halte dabei R gedrückt. So öffnet sich hbmenu.', 'Wähle Kinora. Starte es nicht über das Album, sonst reicht der Speicher nicht für Filme.'], note: 'Das ist eine erste, einfache Version, die noch nicht auf einer echten Konsole getestet wurde. Eine veränderte Konsole kann zur Sperre deines Nintendo-Kontos führen.' }
      },
      can: [['Profile „Wer schaut?“', 'Alle im Haushalt haben ihre eigene Liste und ihren eigenen Stand. Auf Android, iPhone, iPad, Fernsehern und Windows.'], ['Weiterschauen', 'Auf dem Handy anfangen, am Fernseher zu Ende schauen. Der Server merkt sich die Stelle.'], ['Ton und Untertitel', 'Tonspur und Untertitel wechselst du, während der Film läuft.'], ['Magic Remote', 'Auf LG funktionieren Zeiger und Rad, und du kannst in den Fortschrittsbalken klicken.'], ['Bildschirmschoner aus deinen Filmen', 'Nach zwei Minuten Pause zeigt er Filmhintergründe und die Uhrzeit. Beim Schauen bleibt er aus. Auf iPhone und iPad gibt es ihn nicht.'], ['Drei Sprachen', 'Polnisch, Englisch und Deutsch. Die Windows-Version gibt es auf Polnisch und Englisch.']],
      faq: [['Brauche ich einen eigenen Server?', 'Ja. Kinora enthält keine Filme. Die App verbindet sich mit dem Server, auf dem deine Sammlung liegt: Jellyfin oder <a href="serwer.html">Kinora-Server</a>.'], ['Kostet das etwas?', 'Nein. Die App ist kostenlos und quelloffen.'], ['Gibt es eine Version für iPhone oder iPad?', 'Ja, ab iOS und iPadOS 16. Sie ist nicht im App Store und wird deshalb vom Computer aus installiert. <a href="#ios">Zu den Schritten</a>.'], ['Warum ist sie nicht im Samsung- oder LG-Store?', 'Im Moment wird sie über den Entwicklermodus installiert. Die Schritte stehen bei jedem Fernseher.'], ['Etwas funktioniert nicht. Was tun?', 'Schreib in den <a href="https://github.com/gekomod/kinora/issues">GitHub-Issues</a>, welches Gerät du nutzt und auf welchem Bildschirm es passiert. Ein Foto hilft sehr.']]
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
    each('[data-alt]', function (e) { e.alt = t[e.dataset.alt]; });
    each('[data-lang]', function (b) { b.setAttribute('aria-pressed', b.dataset.lang === l); });
    $('pick').setAttribute('aria-label', t.device);
    $('pick').innerHTML = DEVICES.map(function (d) { return '<button type="button" role="radio" data-id="' + d.id + '"><svg viewBox="' + LOGO[d.id][0] + '" aria-hidden="true">' + LOGO[d.id][1] + '</svg>' + t.devices[d.id].name + '</button>'; }).join('');
    var pairs = function (list) { return list.map(function (c) { return '<div><dt>' + c[0] + '</dt><dd>' + c[1] + '</dd></div>'; }).join(''); };
    $('can').innerHTML = pairs(t.can);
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
