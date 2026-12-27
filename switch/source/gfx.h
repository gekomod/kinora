// Proste rysowanie na OpenGL ES 2: prostokąty, teksty i obrazki. mpv rysuje film w tym samym kontekście.
#pragma once
#include <string>
#include <SDL.h>

struct Color {
    Uint8 r, g, b, a = 255;
};

struct Texture {
    unsigned id = 0;
    int w = 0, h = 0;
};

namespace gfx {
constexpr int W = 1280, H = 720;
void init();
void begin();  // przywraca stan po mpv
void yield();  // czysty stan OpenGL dla mpv
void rect(float x, float y, float w, float h, Color color);
void brighten(float gain);  // rozjaśnia to, co już narysowane; 1.5 to o połowę
void frame(float x, float y, float w, float h, float thickness, Color color);
void gradient(float x, float y, float w, float h, Color top, Color bottom);
Texture upload(SDL_Surface* surface);
void release(Texture& texture);
void image(const Texture& texture, float x, float y, float w, float h, Uint8 alpha = 255);  // przycina do proporcji
int text(const std::string& value, float x, float y, int size, Color color, float maxWidth = 0);
int textWidth(const std::string& value, int size);
int wrapped(const std::string& value, float x, float y, int size, Color color, float width, int lines);
void save(const std::string& file);  // zrzut ekranu (testy)
}
