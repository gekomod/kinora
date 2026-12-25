#pragma once
#include <string>

namespace i18n {
// Kod języka konsoli: "pl", "en" albo "de" (inne dostają angielski).
void setLanguage(const std::string& code);
const std::string& language();
}
// Kluczem jest tekst polski. {0} zastępuje drugi argument.
std::string T(const char* text, const std::string& value = "");
