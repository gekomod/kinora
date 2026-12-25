// FFmpeg na Switcha nie ma TLS. Ten pośrednik słucha tylko na 127.0.0.1,
// pobiera film przez libcurl (który https umie) i podaje go odtwarzaczowi po zwykłym http.
#pragma once
#include <string>

namespace proxy {
// Zwraca adres lokalny zastępujący `base`, albo pusty napis, gdy się nie udało.
std::string start(const std::string& base);
void stop();
}
