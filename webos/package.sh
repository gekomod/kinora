#!/usr/bin/env bash
# Buduje Kinora .ipk dla LG webOS. Użycie: webos/package.sh wersja wynik.ipk (wcześniej: npm install w webos/)
# Obok paczki zapisuje Kinora-LG.json: sam kod, który zainstalowana aplikacja pobiera przy aktualizacji.
set -euo pipefail
version="${1:-0.1.0}"
out="$(realpath -m "${2:-Kinora-LG.ipk}")"
cd "$(dirname "$0")"
tmp="$(mktemp -d)"
node build.js "$tmp/code" "$version"
node ../tizen/bundle.js "$version" "$(dirname "$out")/Kinora-LG.json" "$tmp/code"
node build.js "$tmp/app" "$version" updates
npx --no-install ares-package --no-minify -o "$tmp/out" "$tmp/app"
cp "$tmp"/out/*.ipk "$out"
node manifest.js "$version" "$out"
rm -rf "$tmp"
