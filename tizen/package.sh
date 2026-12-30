#!/usr/bin/env bash
# Buduje niepodpisany Kinora.wgt. Podpisuje go instalator (np. Apps2Samsung) certyfikatem właściciela TV.
set -euo pipefail
version="${1:-0.1.0}"
required="${3:-4.0}"
# Ścieżka wyniku liczona od miejsca wywołania, nie od katalogu skryptu.
out="$(realpath -m "${2:-Kinora.wgt}")"
cd "$(dirname "$0")"
tmp="$(mktemp -d)"
cp -r config.xml index.html icon.png css js "$tmp"
sed -i "s/ version=\"0\.1\.0\" viewmodes/ version=\"$version\" viewmodes/" "$tmp/config.xml"
# Skrypty uruchamia boot.js: te z paczki albo nowsze, pobrane z wydania. UPDATE_URL i UPDATE_PREFIX tylko do prób.
cp boot.js "$tmp"
url="${UPDATE_URL:-https://api.github.com/repos/gekomod/kinora/releases/latest}"
prefix="${UPDATE_PREFIX:-https://github.com/gekomod/kinora/releases/download/}"
files="$(grep -oE 'src="js/[a-z0-9]+\.js"' index.html | sed -E "s#src=\"js/(.*)\"#'\1'#" | paste -sd, -)"
sed -i '/<script src="js\//d' "$tmp/index.html"
sed -i "s#</body>#  <script src=\"config.js\"></script>\n  <script src=\"boot.js\"></script>\n&#" "$tmp/index.html"
echo "window.BOOT = { version: '$version', files: [$files], asset: 'Kinora-Samsung.json', url: '$url', prefix: '$prefix' };" > "$tmp/config.js"
sed -i "s/required_version=\"4\.0\"/required_version=\"$required\"/" "$tmp/config.xml"
rm -f "$out"
(cd "$tmp" && zip -qr "$out" .)
rm -rf "$tmp"
