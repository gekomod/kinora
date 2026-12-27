#!/usr/bin/env bash
# Buduje Kinora.nro. Wymaga devkitPro (najprościej w obrazie devkitpro/devkita64).
# Użycie: ./build.sh WERSJA
set -euo pipefail
cd "$(dirname "$0")"
VERSION="${1:-0.1.0}"
BUILD="${VERSION##*.}"
LIBS="switch-sdl2 switch-sdl2_ttf switch-sdl2_image switch-curl switch-libmpv switch-mesa switch-pkg-config"
dkp-pacman -Q $LIBS >/dev/null 2>&1 || dkp-pacman -Sy --needed --noconfirm $LIBS

# shellcheck disable=SC1091
source "$DEVKITPRO/switchvars.sh"
PKG=aarch64-none-elf-pkg-config
DEPS="mpv sdl2 SDL2_ttf SDL2_image libcurl glesv2 egl"

rm -rf build && mkdir -p build
for f in source/*.cpp; do
  echo "$f"
  # shellcheck disable=SC2086
  aarch64-none-elf-g++ -std=gnu++17 -O2 -Wall $ARCH -D__SWITCH__ -DKINORA_BUILD="$BUILD" -ffunction-sections -fdata-sections \
    $CPPFLAGS -I"$DEVKITPRO/libnx/include" -Ithird_party $($PKG --cflags $DEPS) -c "$f" -o "build/$(basename "${f%.cpp}").o"
done
# shellcheck disable=SC2086
aarch64-none-elf-g++ -specs="$DEVKITPRO/libnx/switch.specs" $ARCH -Wl,--gc-sections build/*.o \
  $LDFLAGS -L"$DEVKITPRO/libnx/lib" $($PKG --static --libs $DEPS) -lnx -o build/kinora.elf

nacptool --create "Kinora" "gekomod" "$VERSION" build/kinora.nacp
elf2nro build/kinora.elf build/Kinora.nro --icon=icon.jpg --nacp=build/kinora.nacp
ls -l build/Kinora.nro
# Czy odtwarzacz umie otwierać adresy https:// (do logu budowania).
aarch64-none-elf-nm "$PORTLIBS_PREFIX/lib/libavformat.a" 2>/dev/null | grep -E ' [DR] ff_(https|http|hls)_(protocol|demuxer)$' || true
