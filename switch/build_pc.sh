#!/usr/bin/env bash
# Wersja na komputer, tylko do testów.
set -euo pipefail
cd "$(dirname "$0")"
g++ -std=gnu++17 -O1 -Wall -Ithird_party $(pkg-config --cflags sdl2 SDL2_ttf SDL2_image mpv libcurl) source/*.cpp \
  -o "${1:-kinora-pc}" $(pkg-config --libs sdl2 SDL2_ttf SDL2_image mpv libcurl glesv2) -lpthread
