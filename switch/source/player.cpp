#include "player.h"
#include "gfx.h"
#include <SDL.h>
#include <algorithm>
#include <clocale>
#include <cstdlib>
#include <mpv/client.h>
#include <mpv/render_gl.h>

namespace {
void* address(void*, const char* name) { return SDL_GL_GetProcAddress(name); }

// 200% to +10 dB, czyli mniej więcej dwa razy głośniej dla ucha. Ogranicznik pilnuje, żeby głośne sceny nie trzeszczały.
std::string boostFilter(int percent) {
    if (percent <= 100) return "";
    return "@boost:lavfi=[aformat=sample_fmts=fltp:channel_layouts=stereo|mono,volume=" + std::to_string((percent - 100) / 10.0) +
           "dB,alimiter=limit=0.95:attack=5:release=80:level=false]";
}
}

bool Player::open(const std::string& url, double start, const std::string& languages, const std::vector<std::string>& subtitles) {
    close();
    setlocale(LC_NUMERIC, "C");
    mpv = mpv_create();
    if (!mpv) return false;
    mpv_set_option_string(mpv, "vo", "libmpv");
    // Bez pośrednich buforów: lżej dla konsoli, a z nimi obraz bywał czarny (Mesa na komputerze).
    mpv_set_option_string(mpv, "gpu-dumb-mode", "yes");
    mpv_set_option_string(mpv, "hwdec", "auto-safe");
    // Procesor konsoli: cztery wątki i tańsze filtrowanie.
    mpv_set_option_string(mpv, "vd-lavc-threads", "4");
    mpv_set_option_string(mpv, "vd-lavc-fast", "yes");
    mpv_set_option_string(mpv, "vd-lavc-skiploopfilter", "nonref");
    mpv_set_option_string(mpv, "demuxer-max-bytes", "48MiB");
    mpv_set_option_string(mpv, "alang", languages.c_str());
    mpv_set_option_string(mpv, "start", std::to_string(static_cast<long long>(start)).c_str());
    mpv_set_option_string(mpv, "af", boostFilter(level).c_str());
    filtered = std::max(100, level);
    mpv_set_option_string(mpv, "volume", std::to_string(std::min(level, 100)).c_str());
    if (const char* file = getenv("KINORA_PCM")) {  // test: dźwięk do pliku
        mpv_set_option_string(mpv, "ao", "pcm");
        mpv_set_option_string(mpv, "ao-pcm-file", file);
    } else if (getenv("KINORA_MUTE")) mpv_set_option_string(mpv, "ao", "null");
    if (mpv_initialize(mpv) < 0) return false;
    mpv_opengl_init_params gl{address, nullptr};
    mpv_render_param params[] = {{MPV_RENDER_PARAM_API_TYPE, const_cast<char*>(MPV_RENDER_API_TYPE_OPENGL)},
                                 {MPV_RENDER_PARAM_OPENGL_INIT_PARAMS, &gl},
                                 {MPV_RENDER_PARAM_INVALID, nullptr}};
    if (mpv_render_context_create(&render, mpv, params) < 0) return false;
    pending = subtitles;
    state = State::Loading;
    at = 0;
    isPaused = false;
    for (int i = 0; i < 3; ++i) audio[i] = sub[i] = "";
    mpv_observe_property(mpv, 0, "time-pos", MPV_FORMAT_DOUBLE);
    mpv_observe_property(mpv, 0, "pause", MPV_FORMAT_FLAG);
    const char* keys[] = {"title", "lang", "codec"};
    for (int i = 0; i < 3; ++i) {
        mpv_observe_property(mpv, 10 + i, (std::string("current-tracks/audio/") + keys[i]).c_str(), MPV_FORMAT_STRING);
        mpv_observe_property(mpv, 20 + i, (std::string("current-tracks/sub/") + keys[i]).c_str(), MPV_FORMAT_STRING);
    }
    const char* command[] = {"loadfile", url.c_str(), nullptr};
    return mpv_command(mpv, command) >= 0;
}

void Player::close() {
    if (render) mpv_render_context_free(render);
    if (mpv) mpv_terminate_destroy(mpv);
    render = nullptr;
    mpv = nullptr;
}

Player::State Player::poll() {
    while (mpv) {
        mpv_event* event = mpv_wait_event(mpv, 0);
        if (event->event_id == MPV_EVENT_NONE) break;
        if (event->event_id == MPV_EVENT_PROPERTY_CHANGE) {
            auto* property = static_cast<mpv_event_property*>(event->data);
            std::string name = property->name;
            std::string* slot = event->reply_userdata >= 20 ? &sub[event->reply_userdata - 20]
                                : event->reply_userdata >= 10 ? &audio[event->reply_userdata - 10] : nullptr;
            if (slot) *slot = property->format == MPV_FORMAT_STRING ? *static_cast<char**>(property->data) : "";
            else if (name == "time-pos" && property->format == MPV_FORMAT_DOUBLE) at = *static_cast<double*>(property->data);
            else if (name == "pause" && property->format == MPV_FORMAT_FLAG) isPaused = *static_cast<int*>(property->data) != 0;
        }
        if (event->event_id == MPV_EVENT_FILE_LOADED) {
            state = State::Playing;
            for (const std::string& url : pending) {
                const char* command[] = {"sub-add", url.c_str(), "auto", nullptr};
                mpv_command_async(mpv, 0, command);
            }
        }
        if (event->event_id == MPV_EVENT_END_FILE) {
            auto* end = static_cast<mpv_event_end_file*>(event->data);
            if (end->reason == MPV_END_FILE_REASON_EOF) state = State::Ended;
            if (end->reason == MPV_END_FILE_REASON_ERROR) state = State::Failed;
        }
    }
    return state;
}

void Player::draw() {
    if (!render) return;
    mpv_render_context_update(render);
    mpv_opengl_fbo fbo{0, gfx::W, gfx::H, 0};
    int flip = 1;
    mpv_render_param params[] = {{MPV_RENDER_PARAM_OPENGL_FBO, &fbo}, {MPV_RENDER_PARAM_FLIP_Y, &flip}, {MPV_RENDER_PARAM_INVALID, nullptr}};
    mpv_render_context_render(render, params);
}

void Player::togglePause() {
    const char* command[] = {"cycle", "pause", nullptr};
    if (mpv) mpv_command_async(mpv, 0, command);
}
void Player::seek(double seconds) {
    if (!mpv) return;
    std::string amount = std::to_string(static_cast<int>(seconds));
    const char* command[] = {"seek", amount.c_str(), "relative", nullptr};
    mpv_command_async(mpv, 0, command);
}
void Player::cycleAudio() {
    const char* command[] = {"cycle", "aid", nullptr};
    if (mpv) mpv_command_async(mpv, 0, command);
}
void Player::setBoost(int percent) {
    percent = std::max(0, std::min(200, percent));
    if (percent == level) return;
    level = percent;
    if (!mpv) return;
    // W trakcie ruchu zmieniamy tylko moc działającego filtra: zakładanie go od nowa przerywałoby dźwięk.
    // mpv zapomina taką zmianę po przewinięciu i odrzuca ją, zanim filtr ruszy, dlatego na koniec jest keepBoost().
    if (filtered == 100 && level > 100) keepBoost();
    else if (filtered > 100) {
        std::string gain = std::to_string(std::max(0, level - 100) / 10.0) + "dB";
        const char* command[] = {"af-command", "boost", "volume", gain.c_str(), nullptr};
        mpv_command_async(mpv, 0, command);
    }
    std::string volume = std::to_string(std::min(level, 100));
    const char* command[] = {"set", "volume", volume.c_str(), nullptr};
    mpv_command_async(mpv, 0, command);
}
void Player::keepBoost() {
    int wanted = std::max(100, level);
    if (!mpv || wanted == filtered) return;
    filtered = wanted;
    std::string filter = boostFilter(level);
    const char* command[] = {"af", "set", filter.c_str(), nullptr};
    mpv_command_async(mpv, 0, command);
}
void Player::setSpeed(double speed) {
    std::string value = std::to_string(speed);
    const char* command[] = {"set", "speed", value.c_str(), nullptr};
    if (mpv) mpv_command_async(mpv, 0, command);
}
void Player::cycleSubtitles() {
    const char* command[] = {"cycle", "sid", nullptr};
    if (mpv) mpv_command_async(mpv, 0, command);
}
