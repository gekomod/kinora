#!/usr/bin/env bash
# Testowy Jellyfin w Dockerze z jednym wygenerowanym filmem. Tylko do CI.
set -euo pipefail
mkdir -p "$PWD/testmedia/Film Testowy (2024)"
F="$PWD/testmedia/Film Testowy (2024)/Film Testowy (2024)"
sudo apt-get install -y -qq ffmpeg >/dev/null 2>&1 || (sudo apt-get update -qq && sudo apt-get install -y -qq ffmpeg >/dev/null)
ffmpeg -loglevel error -f lavfi -i testsrc2=size=1280x720:rate=24 -f lavfi -i sine=frequency=300 -t 600 \
  -c:v libx264 -preset ultrafast -pix_fmt yuv420p -g 48 -c:a aac -shortest "$F.mkv"
ffmpeg -loglevel error -f lavfi -i gradients=s=1920x1080:c0=0x0e3a4a:c1=0x2a8c86 -frames:v 1 "$(dirname "$F")/backdrop.jpg"
ffmpeg -loglevel error -f lavfi -i gradients=s=600x900:c0=0x17242d:c1=0x4db6ac -frames:v 1 "$(dirname "$F")/poster.jpg"

docker run -d --name jf -p 8096:8096 -v "$PWD/testmedia:/media" jellyfin/jellyfin:latest >/dev/null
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
json -X POST $J/Library/Refresh
for _ in $(seq 60); do
  n=$(json "$J/Items?recursive=true&includeItemTypes=Movie" | jq .TotalRecordCount)
  [ "$n" -ge 1 ] && exit 0
  sleep 3
done
echo "Film nie pojawił się w bibliotece" >&2
json $J/Library/VirtualFolders >&2 || true
json "$J/Items?recursive=true" >&2 || true
docker exec jf ls -laR /media >&2 || true
docker logs jf 2>&1 | grep -iE "error|warn|scan|media|version" | tail -60 >&2
exit 1
