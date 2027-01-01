#!/usr/bin/env bash
# Testowy Jellyfin w Dockerze z jednym wygenerowanym filmem. Tylko do CI.
set -euo pipefail
mkdir -p "$PWD/testmedia/Filmy/Film Testowy (2024)"
F="$PWD/testmedia/Filmy/Film Testowy (2024)/Film Testowy (2024)"
sudo apt-get install -y -qq ffmpeg >/dev/null 2>&1 || (sudo apt-get update -qq && sudo apt-get install -y -qq ffmpeg >/dev/null)
ffmpeg -loglevel error -f lavfi -i testsrc2=size=1280x720:rate=24 -f lavfi -i sine=frequency=300 -t 600 \
  -c:v libx264 -preset ultrafast -pix_fmt yuv420p -g 48 -c:a aac -shortest "$F.mkv"
ffmpeg -loglevel error -f lavfi -i gradients=s=1920x1080:c0=0x0e3a4a:c1=0x2a8c86 -frames:v 1 "$(dirname "$F")/backdrop.jpg"
ffmpeg -loglevel error -f lavfi -i gradients=s=600x900:c0=0x17242d:c1=0x4db6ac -frames:v 1 "$(dirname "$F")/poster.jpg"

# Kilka tytułów w dwóch bibliotekach (ten sam obraz, różne plakaty i kategorie wiekowe).
add() { # folder tytuł rok wiek kolor
  local d="$PWD/testmedia/$1/$2 ($3)"; mkdir -p "$d"
  ln "$F.mkv" "$d/$2 ($3).mkv"
  ffmpeg -loglevel error -f lavfi -i "gradients=s=600x900:c0=$5:c1=0x17242d" -frames:v 1 "$d/poster.jpg"
  printf '<movie><title>%s</title><year>%s</year><mpaa>PL-%s</mpaa></movie>' "$2" "$3" "$4" > "$d/movie.nfo"
}
add Bajki "Wesoła Łąka" 2019 6 0xc9703a
add Bajki "Mały Żagiel" 2021 6 0x3a7bc9
add Bajki "Dzielny Borsuk i Zaginiona Latarnia" 2016 7 0x7a9c3a
add Bajki "Księżycowy Pociąg" 2007 7 0x8a4fb0
add Bajki "Śnieżna Wyprawa" 2014 6 0x4fb0a8
# Film z linkiem do zwiastuna w metadanych (wolny film Blendera).
add Bajki "Big Buck Bunny" 2008 6 0x5a9a4a
sed -i 's#</movie>#<trailer>https://www.youtube.com/watch?v=aqz-KE-bpKQ</trailer></movie>#' "$PWD/testmedia/Bajki/Big Buck Bunny (2008)/movie.nfo"

# Ten film jest w 1080p i ma napisy w środku: stara Sony Bravia prosi serwer o mniejszy obraz.
B="$PWD/testmedia/Bajki/Dzielny Borsuk i Zaginiona Latarnia (2016)/Dzielny Borsuk i Zaginiona Latarnia (2016).mkv"
rm "$B"
printf '1\n00:00:00,500 --> 00:02:00,000\nNapisy z pliku\n' > "$PWD/testmedia/napisy.srt"
ffmpeg -loglevel error -f lavfi -i testsrc2=size=1920x1080:rate=24 -f lavfi -i sine=frequency=300 -i "$PWD/testmedia/napisy.srt" -t 120 \
  -map 0 -map 1 -map 2 -c:v libx264 -preset ultrafast -pix_fmt yuv420p -g 48 -c:a aac -c:s srt -metadata:s:s:0 language=pol "$B"

# Serial z jednym sezonem i trzema odcinkami.
S="$PWD/testmedia/Seriale/Testowi Odkrywcy (2026)"
mkdir -p "$S/Season 01"
printf '<tvshow><title>Testowi Odkrywcy</title><year>2026</year><mpaa>PL-12</mpaa><rating>8.7</rating><genre>Komedia</genre><genre>Przygodowy</genre><plot>Grupa przyjaciół przypadkiem odkrywa niezwykłe zdolności i musi nauczyć się z nich korzystać.</plot><trailer>https://www.youtube.com/watch?v=aqz-KE-bpKQ</trailer></tvshow>' > "$S/tvshow.nfo"
cp "$(dirname "$F")/backdrop.jpg" "$S/backdrop.jpg"
ffmpeg -loglevel error -f lavfi -i gradients=s=600x900:c0=0x7b3fa0:c1=0x17242d -frames:v 1 "$S/poster.jpg"
n=0
for title in "Niespodziewane moce" "Pierwsza misja" "Rośnie zagrożenie"; do
  n=$((n+1)); E="$S/Season 01/Testowi Odkrywcy S01E0$n"
  ln "$F.mkv" "$E.mkv"
  ffmpeg -loglevel error -f lavfi -i "gradients=s=640x360:c0=0x2a8c86:c1=0x17242d:seed=$n" -frames:v 1 "$E-thumb.jpg"
  printf '<episodedetails><title>%s</title><season>1</season><episode>%s</episode><plot>Zwyczajny dzień zmienia się w chaos, gdy bohaterowie odkrywają coś, czego nie potrafią wyjaśnić.</plot></episodedetails>' "$title" "$n" > "$E.nfo"
done

docker run -d --name jf -p 8096:8096 -v "$PWD/testmedia/Filmy:/media" -v "$PWD/testmedia/Bajki:/bajki" -v "$PWD/testmedia/Seriale:/seriale" jellyfin/jellyfin:latest >/dev/null
J=http://localhost:8096
AUTH='Authorization: MediaBrowser Client="ci", Device="ci", DeviceId="ci", Version="1"'
json() { curl -fsS -H "$AUTH" -H 'Content-Type: application/json' "$@"; }
for _ in $(seq 60); do json $J/Startup/Configuration >/dev/null 2>&1 && break; sleep 3; done
json -X POST $J/Startup/Configuration -d '{"UICulture":"pl","MetadataCountryCode":"PL","PreferredMetadataLanguage":"pl"}'
for _ in $(seq 20); do json $J/Startup/User >/dev/null 2>&1 && break; sleep 2; done
json -X POST $J/Startup/User -d '{"Name":"test","Password":"test1234"}'
json -X POST $J/Startup/Complete
TOKEN=$(json -X POST $J/Users/AuthenticateByName -d '{"Username":"test","Pw":"test1234"}' | jq -r .AccessToken)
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
