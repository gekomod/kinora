// Aktualizacja z wydań na GitHubie.
#pragma once
#include <atomic>
#include <string>

namespace update {
struct Release {
    int build = 0;  // 0: nie ma nic nowego
    std::string url, sha256;
};

int build();  // numer tej wersji: 85 w 0.1.85
bool available();  // false w wersji zbudowanej bez numeru i w testach bez KINORA_UPDATE
// Rzuca HttpError, gdy nie da się sprawdzić.
Release check();
// Pobiera, sprawdza sumę i podmienia plik aplikacji. False: stary plik został na miejscu.
bool install(const Release& release, const std::string& file, std::atomic<int>& percent, const std::atomic<bool>& cancel);
}
