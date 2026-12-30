// Podstrona Kinora-Server w trzech językach. Bez ciasteczek i zewnętrznych skryptów.
(function () {
  var GET = '<pre><code>curl -O https://raw.githubusercontent.com/gekomod/kinora-server/main/docker-compose.yml</code></pre>';
  var RUN = '<pre><code>docker compose up -d</code></pre>';
  var UPDATE = '<code>docker compose pull &amp;&amp; docker compose up -d</code>';
  var IMAGE = '<code>ghcr.io/gekomod/kinora-server:latest</code>';
  var README = 'https://github.com/gekomod/kinora-server#bez-dockera';
  var T = {
    pl: {
      title: 'Kinora-Server: domowy serwer filmów i seriali', skip: 'Przejdź do instalacji', app: 'Aplikacja',
      h1: 'Twój własny serwer filmów w domu',
      lead: 'Kinora-Server trzyma Twoje filmy i seriale w jednym miejscu i podaje je na telefon, telewizor i komputer. Jest darmowy, ma otwarty kod i nie potrzebuje Jellyfin.',
      go: 'Zainstaluj w Dockerze',
      perfH: 'Lekki serwer na .NET 10 i SQLite',
      perfP: 'Gdy nikt nie ogląda, Kinora-Server zajmuje <strong>180 MB RAM</strong> i <strong>0,1% CPU</strong>. Działa w kontenerze Dockera (' + IMAGE + ') na porcie <code>8787</code> i obsługuje aplikacje Kinora oraz protokół Jellyfin.',
      insH: 'Instalacja w Dockerze',
      steps: ['Na komputerze z Dockerem pobierz plik ustawień:' + GET, 'Wpisz w nim foldery ze swoimi filmami i serialami, a potem uruchom serwer:' + RUN, 'Otwórz w przeglądarce http://IP_SERWERA:8787 i załóż konto administratora. Dodaj tam też swój darmowy klucz TMDB, żeby filmy miały opisy i okładki.', 'W Kinorze wpisz adres IP_SERWERA:8787 oraz login i hasło z panelu.'],
      insNote: 'Obraz działa na procesorach amd64 i arm64. <a href="' + README + '">Instalacja bez Dockera</a> jest opisana na GitHubie.',
      canH: 'Co potrafi',
      can: [['Panel w przeglądarce', 'Biblioteki, użytkownicy, urządzenia i kopie zapasowe w jednym miejscu.'], ['Nowe filmy pojawiają się same', 'Serwer zauważa nowe pliki i pobiera do nich opisy i okładki z TMDB.'], ['Osobny postęp dla każdego', 'Każdy użytkownik ma własne „Oglądaj dalej”, obejrzane i ulubione.'], ['Oglądanie bez aplikacji', 'Pod adresem IP_SERWERA:8787/app obejrzysz filmy w przeglądarce telefonu lub komputera.'], ['Filmy, których ekran nie odtworzy', 'Serwer przerabia je w trakcie oglądania dla telewizorów Samsung i LG, Switcha i przeglądarki.'], ['Prośby o filmy', 'Domownik prosi w aplikacji o brakujący tytuł, a Ty w panelu wybierasz „Dodam” albo „Odrzuć”.'], ['Logowanie kodem', 'Aplikacja pokazuje 6 cyfr, a Ty wpisujesz je w panelu. Bez wpisywania hasła pilotem.'], ['Kopia na drugim komputerze', 'Każda kopia bazy może trafiać też do folderu na innym komputerze.']],
      shotsH: 'Zobacz go w środku', capMedia: 'Biblioteka w panelu', capReq: 'Prośby domowników', capPhone: 'Oglądanie w przeglądarce telefonu',
      altPanel: 'Pulpit panelu: kto teraz ogląda i co doszło do biblioteki', altMedia: 'Panel z okładkami filmów i seriali', altReq: 'Panel z listą próśb i przyciskami „Dodam” i „Odrzuć”', altPhone: 'Kinora w przeglądarce telefonu',
      demo: 'Filmy na zrzutach są wymyślone, a obrazki narysowane na potrzeby tej strony.',
      plugH: 'Pluginy, które włączasz sam',
      plug: [['Przenosiny z Jellyfin', 'Przenosi konta, obejrzane filmy i miejsca przerwania. Domownicy logują się starym hasłem.'], ['Pomiń czołówkę', 'Znajduje w nocy czołówki seriali, a w odtwarzaczu pojawia się przycisk do ich pominięcia.'], ['Radarr i Sonarr', 'Gdy zgodzisz się na prośbę, film lub serial od razu trafia do programu, który go szuka.'], ['Discord i Telegram', 'Powiadomienia o nowych filmach, oglądaniu i błędach serwera.']],
      faqH: 'Pytania',
      faq: [['Jak zaktualizować serwer?', 'W folderze z plikiem ustawień uruchom ' + UPDATE + '. Baza i okładki zostają.'], ['Czy serwer może skasować moje filmy?', 'Nie, jeśli zostawisz <code>:ro</code> przy folderach w pliku ustawień. Usuń je tylko wtedy, gdy chcesz kasować filmy z panelu.'], ['Czy mogę oglądać poza domem?', 'Tak, najlepiej przez VPN, na przykład WireGuard lub Tailscale. Nie wystawiaj portu 8787 wprost do internetu.'], ['Czego jeszcze nie ma?', 'Szukanie napisów w sieci i telewizja na żywo działają na razie tylko z Jellyfin.']],
      legal: 'Kinora-Server jest darmowy i ma otwarty kod na licencji GPL-3.0. Nie jest częścią projektu Jellyfin.', all: 'Wszystkie wydania', bug: 'Zgłoś błąd'
    },
    en: {
      title: 'Kinora-Server: a home server for films and series', skip: 'Skip to installation', app: 'App',
      h1: 'Your own film server at home',
      lead: 'Kinora-Server keeps your films and series in one place and plays them on your phone, TV and computer. It is free, open source and doesn’t need Jellyfin.',
      go: 'Install with Docker',
      perfH: 'A light server on .NET 10 and SQLite',
      perfP: 'When nobody is watching, Kinora-Server uses <strong>180 MB of RAM</strong> and <strong>0.1% CPU</strong>. It runs in a Docker container (' + IMAGE + ') on port <code>8787</code> and works with the Kinora apps and the Jellyfin protocol.',
      insH: 'Install with Docker',
      steps: ['On a computer with Docker, download the settings file:' + GET, 'Enter the folders with your films and series in it, then start the server:' + RUN, 'Open http://SERVER_IP:8787 in a browser and create the administrator account. Add your free TMDB key there too, so films get descriptions and posters.', 'In Kinora, enter the address SERVER_IP:8787 and the user name and password from the panel.'],
      insNote: 'The image runs on amd64 and arm64 processors. <a href="' + README + '">Installing without Docker</a> is described on GitHub, in Polish.',
      canH: 'What it can do',
      can: [['A panel in your browser', 'Libraries, users, devices and backups in one place. The panel is in Polish.'], ['New films show up by themselves', 'The server notices new files and gets their descriptions and posters from TMDB.'], ['Separate progress for everyone', 'Each user has their own Continue watching, watched and favourites.'], ['Watching without the app', 'Open SERVER_IP:8787/app to watch in a browser on your phone or computer.'], ['Films your screen can’t play', 'The server converts them as you watch, for Samsung and LG TVs, the Switch and browsers.'], ['Film requests', 'People at home ask for a missing title in the app, and you accept or reject it in the panel.'], ['Sign in with a code', 'The app shows 6 digits and you type them into the panel. No password to enter with a remote.'], ['Backup on another computer', 'Every database backup can also go to a folder on a different computer.']],
      shotsH: 'See it from the inside', capMedia: 'The library in the panel', capReq: 'Requests from people at home', capPhone: 'Watching in a phone browser',
      altPanel: 'Panel dashboard: who is watching now and what is new in the library', altMedia: 'Panel with film and series posters', altReq: 'Panel with a list of requests and buttons to accept or reject them', altPhone: 'Kinora in a phone browser',
      demo: 'The films in the screenshots are made up and the pictures were drawn for this page. The screens are shown in Polish.',
      plugH: 'Plugins you can turn on',
      plug: [['Moving from Jellyfin', 'Brings over accounts, watched films and where you stopped. Everyone signs in with their old password.'], ['Skip intro', 'Finds series intros at night, and the player then shows a button to skip them.'], ['Radarr and Sonarr', 'When you accept a request, the film or series goes straight to the program that looks for it.'], ['Discord and Telegram', 'Notifications about new films, viewing and server errors.']],
      faqH: 'Questions',
      faq: [['How do I update the server?', 'In the folder with the settings file, run ' + UPDATE + '. The database and posters stay.'], ['Can the server delete my films?', 'Not if you keep <code>:ro</code> next to the folders in the settings file. Remove it only if you want to delete films from the panel.'], ['Can I watch away from home?', 'Yes, preferably over a VPN such as WireGuard or Tailscale. Don’t open port 8787 directly to the internet.'], ['What is still missing?', 'Online subtitle search and live TV only work with Jellyfin for now.']],
      legal: 'Kinora-Server is free and open source under GPL-3.0. It is not part of the Jellyfin project.', all: 'All releases', bug: 'Report a problem'
    },
    de: {
      title: 'Kinora-Server: Heimserver für Filme und Serien', skip: 'Zur Installation springen', app: 'App',
      h1: 'Dein eigener Filmserver für zu Hause',
      lead: 'Kinora-Server hält deine Filme und Serien an einem Ort bereit und spielt sie auf Handy, Fernseher und Computer ab. Er ist kostenlos, quelloffen und braucht kein Jellyfin.',
      go: 'Mit Docker installieren',
      perfH: 'Ein schlanker Server mit .NET 10 und SQLite',
      perfP: 'Wenn niemand schaut, belegt Kinora-Server <strong>180 MB RAM</strong> und <strong>0,1 % CPU</strong>. Er läuft in einem Docker-Container (' + IMAGE + ') auf Port <code>8787</code> und unterstützt die Kinora-Apps sowie das Jellyfin-Protokoll.',
      insH: 'Installation mit Docker',
      steps: ['Lade auf einem Computer mit Docker die Einstellungsdatei herunter:' + GET, 'Trage darin die Ordner mit deinen Filmen und Serien ein und starte den Server:' + RUN, 'Öffne http://SERVER_IP:8787 im Browser und lege das Administratorkonto an. Trage dort auch deinen kostenlosen TMDB-Schlüssel ein, damit Filme Beschreibungen und Poster bekommen.', 'Gib in Kinora die Adresse SERVER_IP:8787 sowie Benutzername und Passwort aus dem Panel ein.'],
      insNote: 'Das Image läuft auf amd64- und arm64-Prozessoren. Die <a href="' + README + '">Installation ohne Docker</a> ist auf GitHub beschrieben, auf Polnisch.',
      canH: 'Was er kann',
      can: [['Ein Panel im Browser', 'Bibliotheken, Benutzer, Geräte und Sicherungen an einem Ort. Das Panel ist auf Polnisch.'], ['Neue Filme erscheinen von selbst', 'Der Server bemerkt neue Dateien und holt Beschreibungen und Poster von TMDB.'], ['Eigener Stand für alle', 'Jeder Benutzer hat sein eigenes „Weiterschauen“, Gesehenes und Favoriten.'], ['Schauen ohne App', 'Unter SERVER_IP:8787/app schaust du im Browser auf Handy oder Computer.'], ['Filme, die dein Bildschirm nicht abspielt', 'Der Server wandelt sie beim Schauen um, für Samsung- und LG-Fernseher, die Switch und Browser.'], ['Filmwünsche', 'Wer zu Hause einen Titel vermisst, wünscht ihn sich in der App. Du nimmst ihn im Panel an oder lehnst ab.'], ['Anmelden mit Code', 'Die App zeigt 6 Ziffern, die du im Panel eingibst. Kein Passwort mit der Fernbedienung tippen.'], ['Sicherung auf einem anderen Computer', 'Jede Sicherung der Datenbank kann auch in einen Ordner auf einem anderen Computer gehen.']],
      shotsH: 'So sieht er aus', capMedia: 'Die Bibliothek im Panel', capReq: 'Wünsche aus dem Haushalt', capPhone: 'Schauen im Browser auf dem Handy',
      altPanel: 'Startseite des Panels: wer gerade schaut und was neu ist', altMedia: 'Panel mit Postern von Filmen und Serien', altReq: 'Panel mit einer Liste der Wünsche und Tasten zum Annehmen und Ablehnen', altPhone: 'Kinora im Browser auf dem Handy',
      demo: 'Die Filme auf den Bildern sind erfunden und die Motive wurden für diese Seite gezeichnet. Die Bilder zeigen die polnische Version.',
      plugH: 'Plugins, die du selbst einschaltest',
      plug: [['Umzug von Jellyfin', 'Übernimmt Konten, gesehene Filme und angefangene Stellen. Alle melden sich mit ihrem alten Passwort an.'], ['Intro überspringen', 'Findet nachts die Intros von Serien. Im Player erscheint dann eine Taste zum Überspringen.'], ['Radarr und Sonarr', 'Nimmst du einen Wunsch an, geht der Film oder die Serie direkt an das Programm, das danach sucht.'], ['Discord und Telegram', 'Benachrichtigungen über neue Filme, Wiedergaben und Serverfehler.']],
      faqH: 'Fragen',
      faq: [['Wie aktualisiere ich den Server?', 'Führe im Ordner mit der Einstellungsdatei ' + UPDATE + ' aus. Datenbank und Poster bleiben erhalten.'], ['Kann der Server meine Filme löschen?', 'Nein, solange <code>:ro</code> in der Einstellungsdatei bei den Ordnern steht. Entferne es nur, wenn du Filme im Panel löschen möchtest.'], ['Kann ich unterwegs schauen?', 'Ja, am besten über ein VPN wie WireGuard oder Tailscale. Gib Port 8787 nicht direkt ins Internet frei.'], ['Was fehlt noch?', 'Die Untertitelsuche im Internet und Live-TV funktionieren vorerst nur mit Jellyfin.']],
      legal: 'Kinora-Server ist kostenlos und quelloffen (GPL-3.0). Er gehört nicht zum Jellyfin-Projekt.', all: 'Alle Versionen', bug: 'Fehler melden'
    }
  };

  var $ = function (id) { return document.getElementById(id); };
  var each = function (sel, fn) { Array.prototype.forEach.call(document.querySelectorAll(sel), fn); };
  function remembered() { try { return localStorage.getItem('kinora-lang'); } catch (e) { return null; } }
  function pairs(list) { return list.map(function (c) { return '<div><dt>' + c[0] + '</dt><dd>' + c[1] + '</dd></div>'; }).join(''); }
  function speak(l) {
    var t = T[l];
    document.documentElement.lang = l;
    document.title = t.title;
    each('[data-t]', function (e) { e.textContent = t[e.dataset.t]; });
    each('[data-html]', function (e) { e.innerHTML = t[e.dataset.html]; });
    each('[data-alt]', function (e) { e.alt = t[e.dataset.alt]; });
    each('[data-lang]', function (b) { b.setAttribute('aria-pressed', b.dataset.lang === l); });
    $('steps-srv').innerHTML = t.steps.map(function (s) { return '<li><span>' + s + '</span></li>'; }).join('');
    $('can').innerHTML = pairs(t.can);
    $('plug').innerHTML = pairs(t.plug);
    $('faq').innerHTML = t.faq.map(function (q) { return '<details><summary>' + q[0] + '</summary><p>' + q[1] + '</p></details>'; }).join('');
  }
  each('[data-lang]', function (b) { b.addEventListener('click', function () { try { localStorage.setItem('kinora-lang', b.dataset.lang); } catch (e) { /* tryb prywatny */ } speak(b.dataset.lang); }); });
  // Ten sam wybór języka co na stronie głównej.
  speak([new URLSearchParams(location.search).get('lang'), remembered(), (navigator.language || '').slice(0, 2), 'en'].filter(function (l) { return T[l]; })[0]);
})();
