// Odtwarzacz na libmpv; film rysuje się do bieżącego kontekstu OpenGL.
#pragma once
#include <string>
#include <vector>

struct mpv_handle;
struct mpv_render_context;

class Player {
public:
    enum class State { Loading, Playing, Ended, Failed };

    bool open(const std::string& url, double start, const std::string& audioLanguages, const std::vector<std::string>& subtitles);
    void close();
    State poll();
    void draw();
    void togglePause();
    bool paused() const { return isPaused; }
    void seek(double seconds);
    void cycleAudio();
    void cycleSubtitles();
    void keepBoost();  // koniec zmiany głośności: moc wpisana w filtr na stałe
    void setSpeed(double speed);
    // 0–200%. Powyżej 100% wzmacnia ponad to, na co pozwala konsola; zostaje na następne filmy.
    void setBoost(int percent);
    int boost() const { return level; }
    // Wartości z powiadomień mpv: wątek rysujący nigdy nie pyta go i nie czeka.
    double position() const { return at; }
    std::string audioName() const { return audio[0].empty() ? (audio[1].empty() ? audio[2] : audio[1]) : audio[0]; }
    std::string subtitleName() const { return sub[0].empty() ? (sub[1].empty() ? sub[2] : sub[1]) : sub[0]; }

private:
    double at = 0;
    int level = 100;
    int filtered = 100;  // moc wpisana w filtr; 100 = nie ma filtra
    bool isPaused = false;
    std::string audio[3], sub[3];  // tytuł, język, kodek
    mpv_handle* mpv = nullptr;
    mpv_render_context* render = nullptr;
    std::vector<std::string> pending;
    State state = State::Loading;
};
