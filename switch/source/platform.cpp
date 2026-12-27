#include "platform.h"
#include <cstdlib>
#include <sys/stat.h>
#ifdef __SWITCH__
#include <switch.h>
#endif

namespace platform {
#ifdef __SWITCH__
static PlFontData sharedFont;
static bool dimmed = false, wasAuto = false;
static float wasBrightness = 0;

void init() {
    // Więcej sesji niż domyślne 3: pobieranie plakatów, odtwarzacz i pośrednik czekają na sieć jednocześnie.
    SocketInitConfig sockets = *socketGetDefaultInitConfig();
    sockets.num_bsd_sessions = 12;
    socketInitialize(&sockets);
    sslInitialize(8);
    plInitialize(PlServiceType_User);
    plGetSharedFontByType(&sharedFont, PlSharedFontType_Standard);
    setInitialize();
    appletSetMediaPlaybackState(false);
}
void shutdown() {
    brightness(0);
    setExit();
    plExit();
    sslExit();
    socketExit();
}
std::string systemLanguage() {
    u64 code = 0;
    SetLanguage language = SetLanguage_ENUS;
    if (R_SUCCEEDED(setGetSystemLanguage(&code))) setMakeLanguage(code, &language);
    // Switch nie ma polskiego wśród języków systemu; wybiera się go w aplikacji.
    if (language == SetLanguage_DE) return "de";
    return "en";
}
std::string dataDir() {
    mkdir("sdmc:/switch", 0777);
    mkdir("sdmc:/switch/kinora", 0777);
    return "sdmc:/switch/kinora";
}
TTF_Font* font(int size) {
    return TTF_OpenFontRW(SDL_RWFromConstMem(sharedFont.address, static_cast<int>(sharedFont.size)), 1, size);
}
bool keyboard(const std::string& hint, std::string& value, bool password) {
    SwkbdConfig config;
    char out[256] = {0};
    if (R_FAILED(swkbdCreate(&config, 0))) return false;
    if (password) swkbdConfigMakePresetPassword(&config);
    else swkbdConfigMakePresetDefault(&config);
    swkbdConfigSetGuideText(&config, hint.c_str());
    swkbdConfigSetInitialText(&config, value.c_str());
    Result result = swkbdShow(&config, out, sizeof(out));
    swkbdClose(&config);
    if (R_FAILED(result)) return false;
    value = out;
    return true;
}
// Numery przycisków w SDL2 dla Switcha.
static Key fromButton(int button) {
    switch (button) {
        case 0: return Key::A;
        case 1: return Key::B;
        case 2: return Key::X;
        case 3: return Key::Y;
        case 6: return Key::L;
        case 7: return Key::R;
        case 10: return Key::Plus;
        case 12: case 16: return Key::Left;
        case 13: case 17: return Key::Up;
        case 14: case 18: return Key::Right;
        case 15: case 19: return Key::Down;
        default: return Key::None;
    }
}
// Ustawienia nie zapisujemy w konsoli, więc poza Kinorą wszystko zostaje po staremu.
void brightness(int percent) {
    if (percent <= 0 && !dimmed) return;
    if (R_FAILED(lblInitialize())) return;
    if (percent > 0) {
        if (!dimmed) {
            dimmed = R_SUCCEEDED(lblGetCurrentBrightnessSetting(&wasBrightness));
            if (R_FAILED(lblIsAutoBrightnessControlEnabled(&wasAuto))) wasAuto = false;
        }
        if (dimmed) {
            if (wasAuto) lblDisableAutoBrightnessControl();
            lblSetCurrentBrightnessSetting(percent / 100.0f);
            lblApplyCurrentBrightnessSettingToBacklight();
        }
    } else {
        lblSetCurrentBrightnessSetting(wasBrightness);
        if (wasAuto) lblEnableAutoBrightnessControl();
        lblApplyCurrentBrightnessSettingToBacklight();
        dimmed = false;
    }
    lblExit();
}
int currentBrightness() {
    float value = 1;
    if (R_FAILED(lblInitialize())) return 100;
    if (R_FAILED(lblGetCurrentBrightnessSetting(&value))) value = 1;
    lblExit();
    return static_cast<int>(value * 100 + 0.5f);
}
std::string self(int argc, char** argv) {
    struct stat info;
    std::string file = argc > 0 && argv && argv[0] ? argv[0] : "";
    if (file.size() > 1 && file.front() == '"' && file.back() == '"') file = file.substr(1, file.size() - 2);
    if (file.rfind("sdmc:/", 0) != 0 || stat(file.c_str(), &info) != 0) file = "sdmc:/switch/Kinora.nro";
    return stat(file.c_str(), &info) == 0 ? file : "";
}
bool startNext(const std::string& file) {
    return envHasNextLoad() && R_SUCCEEDED(envSetNextLoad(file.c_str(), ("\"" + file + "\"").c_str()));
}
Key keyFor(const SDL_Event& event) {
    return event.type == SDL_JOYBUTTONDOWN ? fromButton(event.jbutton.button) : Key::None;
}
#else
void init() {}
void shutdown() {}
std::string systemLanguage() {
    const char* lang = getenv("LANG");
    return lang ? std::string(lang).substr(0, 2) : "en";
}
std::string dataDir() {
    const char* dir = getenv("KINORA_DATA");
    std::string out = dir ? dir : "/tmp/kinora-switch";
    mkdir(out.c_str(), 0777);
    return out;
}
TTF_Font* font(int size) { return TTF_OpenFont("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", size); }
bool keyboard(const std::string&, std::string& value, bool) {
    // Test podaje kolejne wpisy w KINORA_TYPE, rozdzielone średnikiem.
    static std::string queue = getenv("KINORA_TYPE") ? getenv("KINORA_TYPE") : "";
    if (queue.empty()) return false;
    auto at = queue.find(';');
    value = queue.substr(0, at);
    queue = at == std::string::npos ? "" : queue.substr(at + 1);
    return true;
}
void brightness(int) {}
int currentBrightness() { return 60; }
std::string self(int, char**) { return getenv("KINORA_SELF") ? getenv("KINORA_SELF") : ""; }
bool startNext(const std::string&) { return true; }
Key keyFor(const SDL_Event& event) {
    if (event.type != SDL_KEYDOWN) return Key::None;
    switch (event.key.keysym.sym) {
        case SDLK_UP: return Key::Up;
        case SDLK_DOWN: return Key::Down;
        case SDLK_LEFT: return Key::Left;
        case SDLK_RIGHT: return Key::Right;
        case SDLK_RETURN: return Key::A;
        case SDLK_ESCAPE: return Key::B;
        case SDLK_x: return Key::X;
        case SDLK_y: return Key::Y;
        case SDLK_l: return Key::L;
        case SDLK_r: return Key::R;
        case SDLK_q: return Key::Plus;
        default: return Key::None;
    }
}
#endif
}  // namespace platform
