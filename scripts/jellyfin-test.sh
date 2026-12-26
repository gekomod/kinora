#!/usr/bin/env bash
# Testowy Jellyfin w Dockerze z jednym wygenerowanym filmem. Tylko do CI.
set -euo pipefail
A="$PWD/demo-art"; T="$PWD/testmedia"; mkdir -p "$T"
sudo apt-get install -y -qq ffmpeg >/dev/null 2>&1 || (sudo apt-get update -qq && sudo apt-get install -y -qq ffmpeg >/dev/null)
ffmpeg -loglevel error -loop 1 -framerate 2 -i "$A/polaris-b.jpg" -t 5640 -c:v libx264 -preset ultrafast -tune stillimage -pix_fmt yuv420p "$T/f.mkv"
add() { local d="$T/$1/$2 ($3)"; mkdir -p "$d"; ln "$T/f.mkv" "$d/$2 ($3).mkv"; cp "$A/$4-p.jpg" "$d/poster.jpg"; cp "$A/$4-b.jpg" "$d/backdrop.jpg"; cp "$A/$4-l.png" "$d/logo.png"
  printf '<movie><title>%s</title><year>%s</year><mpaa>PL-7</mpaa><rating>7.9</rating><genre>Animacja</genre><genre>Przygodowy</genre><plot>Zimowa załoga obserwatorium odbiera sygnał, którego nie powinno być.</plot></movie>' "$2" "$3" > "$d/movie.nfo"; }
mkdir -p "$T/Filmy" "$T/Bajki"
add Filmy "Stacja Polaris" 2025 polaris
add Bajki "Wesoła Łąka" 2024 laka
add Bajki "Mały Żagiel" 2020 zagiel
add Bajki "Księżycowy Pociąg" 2021 pociag
add Bajki "Śnieżna Wyprawa" 2022 sniezna
add Bajki "Dolina Wiatru" 2023 wydmy
add Bajki "Ostatnia Latarnia" 2025 latarnia
S="$T/Seriale/Odkrywcy Północy (2026)"; mkdir -p "$S/Season 01"
printf '<tvshow><title>Odkrywcy Północy</title><year>2026</year><rating>8.7</rating><genre>Przygodowy</genre><plot>Troje przyjaciół rusza za zorzą.</plot></tvshow>' > "$S/tvshow.nfo"
cp "$A/polnoc-p.jpg" "$S/poster.jpg"; cp "$A/polnoc-b.jpg" "$S/backdrop.jpg"; cp "$A/polnoc-l.png" "$S/logo.png"
for n in 1 2 3; do ln "$T/f.mkv" "$S/Season 01/Odkrywcy Północy S01E0$n.mkv"; done

docker run -d --name jf -p 8096:8096 -v "$PWD/testmedia/Filmy:/media" -v "$PWD/testmedia/Bajki:/bajki" -v "$PWD/testmedia/Seriale:/seriale" jellyfin/jellyfin:latest >/dev/null
J=http://localhost:8096
AUTH='Authorization: MediaBrowser Client="ci", Device="ci", DeviceId="ci", Version="1"'
json() { curl -fsS -H "$AUTH" -H 'Content-Type: application/json' "$@"; }
for _ in $(seq 60); do json $J/Startup/Configuration >/dev/null 2>&1 && break; sleep 3; done
json -X POST $J/Startup/Configuration -d '{"UICulture":"pl","MetadataCountryCode":"PL","PreferredMetadataLanguage":"pl"}'
for _ in $(seq 20); do json $J/Startup/User >/dev/null 2>&1 && break; sleep 2; done
json -X POST $J/Startup/User -d '{"Name":"Ola","Password":"test1234"}'
json -X POST $J/Startup/Complete
TOKEN=$(json -X POST $J/Users/AuthenticateByName -d '{"Username":"Ola","Pw":"test1234"}' | jq -r .AccessToken)
AUTH="$AUTH, Token=\"$TOKEN\""
json -X POST "$J/Library/VirtualFolders?name=Filmy&collectionType=movies&paths=%2Fmedia&refreshLibrary=true" -d '{"LibraryOptions":{"PathInfos":[{"Path":"/media"}]}}'
json -X POST "$J/Library/VirtualFolders?name=Bajki&collectionType=movies&paths=%2Fbajki&refreshLibrary=true" -d '{"LibraryOptions":{"PathInfos":[{"Path":"/bajki"}]}}'
json -X POST "$J/Library/VirtualFolders?name=Seriale&collectionType=tvshows&paths=%2Fseriale&refreshLibrary=true" -d '{"LibraryOptions":{"PathInfos":[{"Path":"/seriale"}]}}'
json -X POST $J/Library/Refresh
for _ in $(seq 60); do
  n=$(json "$J/Items?recursive=true&includeItemTypes=Movie" | jq .TotalRecordCount)
  e=$(json "$J/Items?recursive=true&includeItemTypes=Episode" | jq .TotalRecordCount)
  [ "$n" -ge 7 ] && [ "$e" -ge 3 ] && exit 0
  sleep 3
done
echo "Film nie pojawił się w bibliotece" >&2
json $J/Library/VirtualFolders >&2 || true
json "$J/Items?recursive=true" >&2 || true
docker exec jf ls -laR /media >&2 || true
docker logs jf 2>&1 | grep -iE "error|warn|scan|media|version" | tail -60 >&2
exit 1
