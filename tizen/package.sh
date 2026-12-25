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
sed -i "s#<script src=\"js/lib.js\"></script>#<script>window.APP_VERSION='$version';</script>\n  &#" "$tmp/index.html"
sed -i "s/required_version=\"4\.0\"/required_version=\"$required\"/" "$tmp/config.xml"
rm -f "$out"
(cd "$tmp" && zip -qr "$out" .)
rm -rf "$tmp"
