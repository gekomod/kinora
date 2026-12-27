// Wszystko, co różni konsolę od komputera (na komputerze tylko do testów).
#pragma once
#include <string>
#include <SDL.h>
#include <SDL_ttf.h>

enum class Key { None, Up, Down, Left, Right, A, B, X, Y, L, R, Plus };

namespace platform {
void init();
void shutdown();
std::string systemLanguage();
std::string dataDir();
TTF_Font* font(int size);
// Klawiatura ekranowa; false, gdy anulowano.
bool keyboard(const std::string& hint, std::string& value, bool password);
Key keyFor(const SDL_Event& event);
// Jasność ekranu konsoli w procentach; 0 przywraca tę z ustawień konsoli.
void brightness(int percent);
int currentBrightness();
// Plik, z którego działa aplikacja; pusty, gdy nie wiadomo.
std::string self(int argc, char** argv);
// Po wyjściu uruchamia podany plik; false, gdy trzeba to zrobić ręcznie.
bool startNext(const std::string& file);
}
