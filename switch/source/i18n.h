#pragma once
#include <string>

namespace i18n {
// "pl", "en" albo "de" (inne dostają angielski).
void setLanguage(const std::string& code);
const std::string& language();
// Przełącza na następny: polski, angielski, niemiecki.
void next();
const char* name();
}
// Kluczem jest tekst polski. {0} zastępuje drugi argument.
std::string T(const char* text, const std::string& value = "");
