#include "gfx.h"
#include "platform.h"
#include <GLES2/gl2.h>
#include <SDL_image.h>
#include <map>
#include <vector>

namespace {
GLuint program = 0;
GLint uTextured;
Texture white;
std::map<int, TTF_Font*> fonts;
struct Cached {
    Texture texture;
    unsigned used;
};
std::map<std::string, Cached> texts;
unsigned frameNumber = 0;

GLuint compile(GLenum type, const char* source) {
    GLuint shader = glCreateShader(type);
    glShaderSource(shader, 1, &source, nullptr);
    glCompileShader(shader);
    return shader;
}

TTF_Font* font(int size) {
    TTF_Font*& f = fonts[size];
    if (!f) f = platform::font(size);
    return f;
}

void quad(float x, float y, float w, float h, float u0, float v0, float u1, float v1, Color top, Color bottom, bool textured) {
    float l = x / gfx::W * 2 - 1, r = (x + w) / gfx::W * 2 - 1, t = 1 - y / gfx::H * 2, b = 1 - (y + h) / gfx::H * 2;
    const float data[] = {
        l, t, u0, v0, top.r / 255.f, top.g / 255.f, top.b / 255.f, top.a / 255.f,
        r, t, u1, v0, top.r / 255.f, top.g / 255.f, top.b / 255.f, top.a / 255.f,
        l, b, u0, v1, bottom.r / 255.f, bottom.g / 255.f, bottom.b / 255.f, bottom.a / 255.f,
        r, b, u1, v1, bottom.r / 255.f, bottom.g / 255.f, bottom.b / 255.f, bottom.a / 255.f,
    };
    glUniform1f(uTextured, textured ? 1.f : 0.f);
    glVertexAttribPointer(0, 2, GL_FLOAT, GL_FALSE, 8 * sizeof(float), data);
    glVertexAttribPointer(1, 2, GL_FLOAT, GL_FALSE, 8 * sizeof(float), data + 2);
    glVertexAttribPointer(2, 4, GL_FLOAT, GL_FALSE, 8 * sizeof(float), data + 4);
    glDrawArrays(GL_TRIANGLE_STRIP, 0, 4);
}
}  // namespace

namespace gfx {
void init() {
    program = glCreateProgram();
    glAttachShader(program, compile(GL_VERTEX_SHADER,
        "attribute vec2 p; attribute vec2 t; attribute vec4 c; varying vec2 vt; varying vec4 vc;"
        "void main() { vt = t; vc = c; gl_Position = vec4(p, 0.0, 1.0); }"));
    glAttachShader(program, compile(GL_FRAGMENT_SHADER,
        "precision mediump float; uniform sampler2D s; uniform float textured; varying vec2 vt; varying vec4 vc;"
        "void main() { gl_FragColor = textured > 0.5 ? texture2D(s, vt) * vc : vc; }"));
    glBindAttribLocation(program, 0, "p");
    glBindAttribLocation(program, 1, "t");
    glBindAttribLocation(program, 2, "c");
    glLinkProgram(program);
    uTextured = glGetUniformLocation(program, "textured");
}

void begin() {
    ++frameNumber;
    glBindFramebuffer(GL_FRAMEBUFFER, 0);
    glBindBuffer(GL_ARRAY_BUFFER, 0);
    glViewport(0, 0, W, H);
    glDisable(GL_DEPTH_TEST);
    glDisable(GL_SCISSOR_TEST);
    glDisable(GL_CULL_FACE);
    glEnable(GL_BLEND);
    glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
    glUseProgram(program);
    glActiveTexture(GL_TEXTURE0);
    glPixelStorei(GL_UNPACK_ALIGNMENT, 4);
    for (int i = 0; i < 3; ++i) glEnableVertexAttribArray(i);
    // Dawno niewidziane napisy zwalniają pamięć.
    if (frameNumber % 300 == 0) {
        for (auto it = texts.begin(); it != texts.end();) {
            if (frameNumber - it->second.used > 300) {
                release(it->second.texture);
                it = texts.erase(it);
            } else ++it;
        }
    }
}

void yield() {
    for (int i = 0; i < 3; ++i) glDisableVertexAttribArray(i);
    glDisable(GL_BLEND);
    glUseProgram(0);
    glBindTexture(GL_TEXTURE_2D, 0);
}

void rect(float x, float y, float w, float h, Color color) { quad(x, y, w, h, 0, 0, 1, 1, color, color, false); }
void gradient(float x, float y, float w, float h, Color top, Color bottom) { quad(x, y, w, h, 0, 0, 1, 1, top, bottom, false); }
void brighten(float gain) {
    Uint8 more = static_cast<Uint8>((gain - 1) * 255);
    glBlendFunc(GL_DST_COLOR, GL_ONE);
    rect(0, 0, W, H, Color{more, more, more});
    glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
}
void frame(float x, float y, float w, float h, float n, Color color) {
    rect(x - n, y - n, w + 2 * n, n, color);
    rect(x - n, y + h, w + 2 * n, n, color);
    rect(x - n, y, n, h, color);
    rect(x + w, y, n, h, color);
}

Texture upload(SDL_Surface* surface) {
    Texture out;
    if (!surface) return out;
    SDL_Surface* rgba = SDL_ConvertSurfaceFormat(surface, SDL_PIXELFORMAT_ABGR8888, 0);
    if (!rgba) return out;
    glGenTextures(1, &out.id);
    glBindTexture(GL_TEXTURE_2D, out.id);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAG_FILTER, GL_LINEAR);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_S, GL_CLAMP_TO_EDGE);
    glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_WRAP_T, GL_CLAMP_TO_EDGE);
    glTexImage2D(GL_TEXTURE_2D, 0, GL_RGBA, rgba->w, rgba->h, 0, GL_RGBA, GL_UNSIGNED_BYTE, rgba->pixels);
    out.w = rgba->w;
    out.h = rgba->h;
    SDL_FreeSurface(rgba);
    return out;
}
void release(Texture& texture) {
    if (texture.id) glDeleteTextures(1, &texture.id);
    texture = Texture();
}

void image(const Texture& t, float x, float y, float w, float h, Uint8 alpha) {
    if (!t.id) return;
    float u = 0, v = 0, source = static_cast<float>(t.w) / t.h, target = w / h;
    if (source > target) u = (1 - target / source) / 2;
    else v = (1 - source / target) / 2;
    glBindTexture(GL_TEXTURE_2D, t.id);
    Color tint{255, 255, 255, alpha};
    quad(x, y, w, h, u, v, 1 - u, 1 - v, tint, tint, true);
}

int textWidth(const std::string& value, int size) {
    int w = 0, h = 0;
    TTF_SizeUTF8(font(size), value.c_str(), &w, &h);
    return w;
}

int text(const std::string& value, float x, float y, int size, Color color, float maxWidth) {
    if (value.empty()) return 0;
    std::string key = std::to_string(size) + "|" + value;
    auto found = texts.find(key);
    if (found == texts.end()) {
        SDL_Surface* surface = TTF_RenderUTF8_Blended(font(size), value.c_str(), SDL_Color{255, 255, 255, 255});
        found = texts.emplace(key, Cached{upload(surface), frameNumber}).first;
        if (surface) SDL_FreeSurface(surface);
    }
    found->second.used = frameNumber;
    const Texture& t = found->second.texture;
    if (!t.id) return 0;
    float w = maxWidth > 0 && t.w > maxWidth ? maxWidth : t.w;
    glBindTexture(GL_TEXTURE_2D, t.id);
    quad(x, y, w, t.h, 0, 0, w / t.w, 1, color, color, true);
    return static_cast<int>(w);
}

int wrapped(const std::string& value, float x, float y, int size, Color color, float width, int lines) {
    std::string line;
    size_t at = 0;
    int drawn = 0;
    while (at < value.size() && drawn < lines) {
        size_t next = value.find(' ', at);
        std::string word = value.substr(at, next == std::string::npos ? std::string::npos : next - at);
        std::string candidate = line.empty() ? word : line + " " + word;
        if (!line.empty() && textWidth(candidate, size) > width) {
            text(drawn == lines - 1 ? line + "…" : line, x, y + drawn * size * 1.4f, size, color, width);
            ++drawn;
            line = word;
        } else line = candidate;
        at = next == std::string::npos ? value.size() : next + 1;
    }
    if (drawn < lines && !line.empty()) text(line, x, y + drawn++ * size * 1.4f, size, color, width);
    return drawn;
}

void save(const std::string& file) {
    std::vector<Uint8> pixels(W * H * 4), flipped(W * H * 4);
    glReadPixels(0, 0, W, H, GL_RGBA, GL_UNSIGNED_BYTE, pixels.data());
    for (int y = 0; y < H; ++y) SDL_memcpy(&flipped[y * W * 4], &pixels[(H - 1 - y) * W * 4], W * 4);
    for (size_t i = 3; i < flipped.size(); i += 4) flipped[i] = 255;
    SDL_Surface* s = SDL_CreateRGBSurfaceWithFormatFrom(flipped.data(), W, H, 32, W * 4, SDL_PIXELFORMAT_ABGR8888);
    IMG_SavePNG(s, file.c_str());
    SDL_FreeSurface(s);
}
}  // namespace gfx
