// Kinora dla Nintendo Switch: logowanie, ekran startowy, biblioteka, serial i odtwarzacz.
#include <SDL_image.h>
#include <curl/curl.h>
#include <nlohmann/json.hpp>
#include <algorithm>
#include <atomic>
#include <cmath>
#include <condition_variable>
#include <cstdio>
#include <ctime>
#include <deque>
#include <fstream>
#include <functional>
#include <map>
#include <memory>
#include <mutex>
#include <set>
#include <thread>
#include "gfx.h"
#include "i18n.h"
#include "jellyfin.h"
#include "platform.h"
#include "player.h"
#include "proxy.h"
#ifdef __SWITCH__
#include <switch.h>
#endif

using nlohmann::json;

namespace {
const Color BG{11, 18, 23}, PANEL{23, 36, 45}, WHITE{255, 255, 255}, MUTED{167, 186, 194}, ACCENT{77, 182, 172}, BUTTON{35, 134, 127}, ERROR_COLOR{255, 138, 128};

// Praca w tle: funkcja liczy w wątku i zwraca to, co ma się wykonać w wątku głównym.
class Worker {
public:
    using Done = std::function<void()>;
    using Job = std::function<Done()>;
    Worker() : thread([this] { run(); }) {}
    ~Worker() {
        {
            std::lock_guard<std::mutex> lock(mutex);
            stop = true;
            jobs.clear();
        }
        wake.notify_all();
        thread.join();
    }
    void post(Job job) {
        std::lock_guard<std::mutex> lock(mutex);
        jobs.push_back(std::move(job));
        ++busy;
        wake.notify_one();
    }
    void deliver() {
        std::deque<Done> ready;
        {
            std::lock_guard<std::mutex> lock(mutex);
            ready.swap(done);
        }
        for (Done& d : ready) {
            if (d) d();
            --busy;
        }
    }
    bool idle() const { return busy == 0; }

private:
    void run() {
        for (;;) {
            Job job;
            {
                std::unique_lock<std::mutex> lock(mutex);
                wake.wait(lock, [this] { return stop || !jobs.empty(); });
                if (stop) return;
                job = std::move(jobs.front());
                jobs.pop_front();
            }
            Done result = job();
            std::lock_guard<std::mutex> lock(mutex);
            done.push_back(std::move(result));
        }
    }
    std::mutex mutex;
    std::condition_variable wake;
    std::deque<Job> jobs;
    std::deque<Done> done;
    std::atomic<int> busy{0};
    bool stop = false;
    std::thread thread;
};

struct Row {
    std::string title;
    std::vector<Item> items;
    bool wide = false;
    int scroll = 0;
};

enum class Kind { Login, Home, Grid, Detail };

struct Screen {
    Kind kind;
    Item item;                // biblioteka, film albo serial
    std::vector<Row> rows;    // start i serial
    std::vector<Item> items;  // siatka
    int row = 0, col = 0, total = 0;
    bool loading = false, failed = false;
};

Jellyfin api;
std::vector<std::shared_ptr<Screen>> stack;
std::unique_ptr<Worker> worker, artist;
Player player;
bool running = true;

std::string address, user, password, message;
int field = 0;

// ---- plakaty ----
std::map<std::string, Texture> posters;
std::deque<std::string> order;

const Texture* poster(const std::string& id, int width) {
    std::string url = api.imageUrl(id, "Primary", width);
    auto found = posters.find(url);
    if (found != posters.end()) return &found->second;
    posters[url] = Texture();
    order.push_back(url);
    if (order.size() > 120) {
        gfx::release(posters[order.front()]);
        posters.erase(order.front());
        order.pop_front();
    }
    Jellyfin client = api;
    artist->post([client, url]() -> Worker::Done {
        try {
            std::string bytes = client.fetch("GET", url);
            SDL_Surface* surface = IMG_Load_RW(SDL_RWFromConstMem(bytes.data(), static_cast<int>(bytes.size())), 1);
            return [url, surface] {
                auto slot = posters.find(url);
                if (slot != posters.end() && !slot->second.id) slot->second = gfx::upload(surface);
                if (surface) SDL_FreeSurface(surface);
            };
        } catch (const HttpError&) {
            return nullptr;
        }
    });
    return nullptr;
}

bool saverEnabled = true;

// ---- zapis logowania ----
std::string settingsFile() { return platform::dataDir() + "/settings.json"; }
void save() {
    std::ofstream(settingsFile()) << json{{"server", api.server}, {"token", api.token}, {"userId", api.userId}, {"deviceId", api.deviceId}, {"language", i18n::language()}, {"saver", saverEnabled}}.dump();
}
void load() {
    std::ifstream in(settingsFile());
    json j = in ? json::parse(in, nullptr, false) : json();
    if (j.is_object()) {
        api.server = j.value("server", "");
        api.token = j.value("token", "");
        api.userId = j.value("userId", "");
        api.deviceId = j.value("deviceId", "");
        i18n::setLanguage(j.value("language", i18n::language()));
        saverEnabled = j.value("saver", true);
    }
    if (api.deviceId.empty() || api.deviceId == "switch") api.deviceId = "switch-" + std::to_string(SDL_GetPerformanceCounter());
}

// ---- wczytywanie ekranów ----
void showLogin() {
    stack.clear();
    auto screen = std::make_shared<Screen>();
    screen->kind = Kind::Login;
    stack.push_back(screen);
    field = 0;
}
void signOut() {
    api.token.clear();
    save();
    showLogin();
}

// Uruchamia zapytanie dla ekranu; wynik przypisuje w wątku głównym.
void load(std::shared_ptr<Screen> screen, std::function<std::function<void(Screen&)>(Jellyfin&)> query) {
    screen->loading = true;
    screen->failed = false;
    Jellyfin client = api;
    worker->post([screen, client, query]() mutable -> Worker::Done {
        try {
            auto apply = query(client);
            return [screen, apply] {
                apply(*screen);
                screen->loading = false;
            };
        } catch (const HttpError& e) {
            long status = e.status;
            return [screen, status] {
                screen->loading = false;
                screen->failed = true;
                if (status == 401) signOut();
            };
        }
    });
}

void loadScreen(std::shared_ptr<Screen> screen) {
    Item target = screen->item;
    if (screen->kind == Kind::Home) {
        load(screen, [](Jellyfin& j) -> std::function<void(Screen&)> {
            std::vector<Item> views = j.views();
            std::vector<Row> rows;
            auto add = [&rows](const std::string& title, std::vector<Item> items, bool wide) {
                if (!items.empty()) rows.push_back(Row{title, std::move(items), wide});
            };
            add(T("Kontynuuj oglądanie"), j.resume(), true);
            add(T("Następne odcinki"), j.nextUp(), true);
            Item out;
            out.type = "SignOut";
            out.name = T("Wyloguj");
            std::vector<Item> tiles = views;
            Item lang;
            lang.type = "Language";
            lang.name = T("Język: {0}", i18n::name());
            tiles.push_back(lang);
            Item idle;
            idle.type = "Saver";
            idle.name = T("Wygaszacz: {0}", saverEnabled ? T("wł.") : T("wył."));
            tiles.push_back(idle);
            tiles.push_back(out);
            add(T("Biblioteki"), tiles, true);
            for (const Item& view : views) add(view.name, j.latest(view.id), false);
            return [rows](Screen& s) { s.rows = rows; };
        });
    } else if (screen->kind == Kind::Grid) {
        int start = static_cast<int>(screen->items.size());
        load(screen, [target, start](Jellyfin& j) -> std::function<void(Screen&)> {
            int total = 0;
            std::vector<Item> page = j.children(target, start, 60, &total);
            return [page, total, start](Screen& s) {
                if (static_cast<int>(s.items.size()) != start) return;
                s.items.insert(s.items.end(), page.begin(), page.end());
                s.total = total;
            };
        });
    } else if (target.type == "Series") {
        load(screen, [target](Jellyfin& j) -> std::function<void(Screen&)> {
            std::vector<Row> rows;
            for (const Item& season : j.seasons(target.id))
                rows.push_back(Row{season.name, j.episodes(target.id, season.id), true});
            return [rows](Screen& s) { s.rows = rows; };
        });
    } else {
        load(screen, [target](Jellyfin& j) -> std::function<void(Screen&)> {
            Item full = j.item(target.id);
            return [full](Screen& s) { s.item = full; };
        });
    }
}

void push(Kind kind, const Item& item) {
    auto screen = std::make_shared<Screen>();
    screen->kind = kind;
    screen->item = item;
    stack.push_back(screen);
    loadScreen(screen);
}

void showHome() {
    stack.clear();
    push(Kind::Home, Item());
}

void signIn() {
    message = T("Łączenie…");
    Jellyfin client = api;
    std::string a = address, u = user, p = password;
    worker->post([client, a, u, p]() mutable -> Worker::Done {
        try {
            client.login(a, u, p);
            return [client] {
                api = client;
                message.clear();
                password.clear();
                save();
                showHome();
            };
        } catch (const HttpError& e) {
            long status = e.status;
            return [status] { message = status == 401 ? T("Błędna nazwa użytkownika lub hasło") : T("Nie można połączyć z serwerem"); };
        }
    });
}

// ---- logowanie kodem ----
struct Quick {
    Jellyfin client;
    std::string code, secret;  // pusty kod: okno zamknięte
    Uint32 pollAt = 0;
} quick;

void startQuick() {
    message = T("Łączenie…");
    Jellyfin client = api;
    std::string a = address;
    worker->post([client, a]() mutable -> Worker::Done {
        try {
            std::string secret, code = client.quickStart(a, &secret);
            return [client, secret, code] {
                message.clear();
                quick.client = client;
                quick.code = code;
                quick.secret = secret;
                quick.pollAt = SDL_GetTicks() + 2000;
            };
        } catch (const HttpError& e) {
            long status = e.status;
            return [status] { message = status ? T("Logowanie kodem jest wyłączone na tym serwerze") : T("Nie można połączyć z serwerem"); };
        }
    });
}

// Co 3 sekundy pyta, czy ktoś zatwierdził kod.
void updateQuick() {
    if (quick.code.empty() || SDL_GetTicks() < quick.pollAt || !worker->idle()) return;
    quick.pollAt = SDL_GetTicks() + 3000;
    Jellyfin client = quick.client;
    std::string secret = quick.secret;
    worker->post([client, secret]() mutable -> Worker::Done {
        try {
            if (!client.quickPoll(secret)) return nullptr;
            return [client, secret] {
                if (quick.code.empty() || quick.secret != secret) return;  // anulowano w trakcie pytania
                quick.code.clear();
                api = client;
                password.clear();
                save();
                showHome();
            };
        } catch (const HttpError& e) {
            long status = e.status;
            return [status, secret] {
                // Chwilowy brak sieci nie przerywa czekania.
                if (!status || quick.code.empty() || quick.secret != secret) return;
                quick.code.clear();
                message = T("Kod wygasł. Spróbuj jeszcze raz.");
            };
        }
    });
}

// ---- odtwarzanie ----
struct Playback {
    bool active = false, started = false, failed = false, wantsServer = false;
    Item item;
    std::string session;
    Uint32 osdUntil = 0, reportAt = 0;
    double last = 0;
} playback;

// ---- wygaszacz ----
// Po 2 minutach bez przycisku i dotyku: tła filmów z tytułem i zegarem. Nigdy w czasie odtwarzania.
struct Saver {
    bool visible = false, awake = false;
    Uint32 delay = 120000, last = 0, busyUntil = 0, changedAt = 0;
    std::vector<Item> items;
    size_t index = 0;
    Texture current, previous;
} saver;
const Uint32 SLIDE = 12000, KEEP_AWAKE = 30 * 60000;

void hideSaver() {
    saver.visible = false;
    gfx::release(saver.current);
    gfx::release(saver.previous);
}

// Zgłasza przycisk albo dotyk. True: tylko zamknął wygaszacz i nie idzie dalej.
bool wake() {
    saver.last = SDL_GetTicks();
    if (!saver.visible) return false;
    hideSaver();
    return true;
}

void loadSlide() {
    if (saver.items.empty()) return;
    std::string url = api.imageUrl(saver.items[saver.index % saver.items.size()].id, "Backdrop", 1280);
    size_t wanted = saver.index;
    Jellyfin client = api;
    artist->post([client, url, wanted]() -> Worker::Done {
        try {
            std::string bytes = client.fetch("GET", url);
            SDL_Surface* surface = IMG_Load_RW(SDL_RWFromConstMem(bytes.data(), static_cast<int>(bytes.size())), 1);
            return [surface, wanted] {
                if (saver.visible && saver.index == wanted && surface) {
                    gfx::release(saver.previous);
                    saver.previous = saver.current;
                    saver.current = gfx::upload(surface);
                    saver.changedAt = SDL_GetTicks();
                }
                if (surface) SDL_FreeSurface(surface);
            };
        } catch (const HttpError&) {
            return nullptr;
        }
    });
}

void showSaver() {
    saver.visible = true;
    saver.index = 0;
    saver.items.clear();
    saver.changedAt = SDL_GetTicks();
    if (api.token.empty()) return;
    Jellyfin client = api;
    worker->post([client]() mutable -> Worker::Done {
        try {
            std::vector<Item> list = client.backdrops();
            return [list] {
                if (!saver.visible) return;
                saver.items = list;
                loadSlide();
            };
        } catch (const HttpError&) {
            return nullptr;
        }
    });
}

void updateSaver(bool playing) {
    Uint32 now = SDL_GetTicks();
    // Przez pół godziny konsola nie przyciemnia ekranu, żeby wygaszacz było widać.
    bool awake = playing || (saverEnabled && now - saver.last < KEEP_AWAKE);
#ifdef __SWITCH__
    bool keep = playback.active || awake;
    if (keep != saver.awake) appletSetMediaPlaybackState(keep);
    awake = keep;
#endif
    saver.awake = awake;
    if (playing) saver.busyUntil = now;
    if (playing || !saverEnabled) {
        if (saver.visible) hideSaver();
        return;
    }
    if (!saver.visible) {
        if (std::min(now - saver.last, now - saver.busyUntil) >= saver.delay) showSaver();
    } else if (now - saver.changedAt >= SLIDE) {
        saver.changedAt = now;
        ++saver.index;
        loadSlide();
    }
}

void drawSaver() {
    gfx::rect(0, 0, gfx::W, gfx::H, Color{0, 0, 0});
    Uint32 age = SDL_GetTicks() - saver.changedAt;
    float zoom = std::min(1.0f, age / static_cast<float>(SLIDE)) * 0.035f;
    Uint8 alpha = static_cast<Uint8>(std::min<Uint32>(255, age * 255 / 1500));
    if (saver.previous.id) gfx::image(saver.previous, -gfx::W * 0.035f, -gfx::H * 0.035f, gfx::W * 1.07f, gfx::H * 1.07f);
    gfx::image(saver.current, -gfx::W * zoom, -gfx::H * zoom, gfx::W * (1 + 2 * zoom), gfx::H * (1 + 2 * zoom), alpha);

    const Item* item = saver.items.empty() ? nullptr : &saver.items[saver.index % saver.items.size()];
    std::string name = item ? item->name : "KINORA", year = item && item->year ? std::to_string(item->year) : "";
    char clock[8];
    std::time_t t = std::time(nullptr);
    std::strftime(clock, sizeof(clock), "%H:%M", std::localtime(&t));
    // Napis wędruje po rogach, żeby nic nie świeciło stale w jednym miejscu.
    bool right = saver.index % 4 == 1 || saver.index % 4 == 2, bottom = saver.index % 4 < 2;
    float y = bottom ? gfx::H - 170 : 40;
    auto line = [&](const std::string& value, int size) {
        float x = right ? gfx::W - 48 - std::min(gfx::textWidth(value, size), 800) : 48;
        gfx::text(value, x + 2, y + 2, size, Color{0, 0, 0, 200}, 800);
        gfx::text(value, x, y, size, WHITE, 800);
        y += size * 1.4f;
    };
    line(name, 34);
    if (!year.empty()) line(year, 20);
    line(clock, 44);
}

void report(const char* kind) {
    Jellyfin client = api;
    Item item = playback.item;
    std::string session = playback.session, k = kind;
    double at = playback.last;
    bool paused = player.paused();
    worker->post([client, item, session, k, at, paused]() mutable -> Worker::Done {
        try {
            client.report(k.c_str(), item, at, paused, session);
        } catch (const HttpError&) {
        }
        return nullptr;
    });
}

void endSession() {
    if (playback.session.empty()) return;
    Jellyfin client = api;
    std::string session = playback.session;
    playback.session.clear();
    worker->post([client, session]() mutable -> Worker::Done {
        try {
            client.stopTranscode(session);
        } catch (const HttpError&) {
        }
        return nullptr;
    });
}

// Adres dla odtwarzacza: https idzie przez lokalnego pośrednika.
std::string proxied;
std::string forPlayer(const std::string& url) {
    if (proxied.empty() || url.rfind(api.server, 0) != 0) return url;
    return proxied + url.substr(api.server.size());
}

std::string languages() {
    const std::string& l = i18n::language();
    return l == "pl" ? "pol,pl" : l == "de" ? "ger,deu,de" : "eng,en";
}

// Otwiera plik: oryginał albo (gdy trzeba) strumień przygotowany przez serwer.
void openStream(bool server, double from) {
    playback.wantsServer = server;
    playback.failed = false;
    std::vector<std::string> subtitles;
    for (const Stream& s : playback.item.streams)
        if (s.type == "Subtitle" && s.external) subtitles.push_back(forPlayer(api.subtitleUrl(playback.item, s.index)));
    gfx::yield();
    if (!server) {
        if (!player.open(forPlayer(api.streamUrl(playback.item)), from, languages(), subtitles)) playback.failed = true;
        return;
    }
    player.close();
    Jellyfin client = api;
    Item item = playback.item;
    worker->post([client, item, from, subtitles]() mutable -> Worker::Done {
        try {
            std::string session, url = client.transcode(item, &session);
            return [url, session, from, subtitles, item] {
                if (!playback.active || playback.item.id != item.id) return;
                playback.session = session;
                if (!player.open(forPlayer(url), from, languages(), subtitles)) playback.failed = true;
            };
        } catch (const HttpError&) {
            return [] { playback.failed = true; };
        }
    });
}

void play(const Item& item, bool fromStart) {
    playback = Playback();
    playback.active = true;
    playback.item = item;
    playback.item.streams.clear();
    playback.last = fromStart ? 0 : item.position / 1e7;
    proxied = api.server.rfind("https://", 0) == 0 ? proxy::start(api.server) : "";
#ifdef __SWITCH__
    appletSetMediaPlaybackState(true);
#endif
    Jellyfin client = api;
    std::string id = item.id;
    double from = playback.last;
    worker->post([client, id, from]() mutable -> Worker::Done {
        try {
            Item full = client.item(id);
            return [full, from] {
                if (!playback.active || playback.item.id != full.id) return;
                playback.item = full;
                openStream(needsTranscode(full), from);
            };
        } catch (const HttpError&) {
            return [] { playback.failed = true; };
        }
    });
}

void stopPlayback() {
    if (!playback.active) return;
    if (playback.started) report("stop");
    player.close();
    proxy::stop();
    endSession();
    playback.active = false;
#ifdef __SWITCH__
    appletSetMediaPlaybackState(false);
#endif
    if (!stack.empty()) {
        Screen& s = *stack.back();
        if (s.kind == Kind::Home || s.kind == Kind::Detail) loadScreen(stack.back());
    }
}

void nextEpisode() {
    Item done = playback.item;
    stopPlayback();
    if (done.type != "Episode" || done.seriesId.empty()) return;
    Jellyfin client = api;
    worker->post([client, done]() mutable -> Worker::Done {
        try {
            std::vector<Item> list = client.episodes(done.seriesId, done.seasonId);
            for (size_t i = 0; i + 1 < list.size(); ++i)
                if (list[i].id == done.id) {
                    Item next = list[i + 1];
                    return [next] { play(next, true); };
                }
        } catch (const HttpError&) {
        }
        return nullptr;
    });
}

void updatePlayback() {
    if (!playback.active || playback.failed) return;
    Player::State state = player.poll();
    if (state == Player::State::Playing) {
        playback.last = player.position() > 0 ? player.position() : playback.last;
        Uint32 now = SDL_GetTicks();
        if (!playback.started) {
            playback.started = true;
            playback.osdUntil = now + 5000;
            playback.reportAt = now + 10000;
            report("start");
        } else if (now > playback.reportAt) {
            playback.reportAt = now + 10000;
            report("progress");
        }
    } else if (state == Player::State::Ended) {
        nextEpisode();
    } else if (state == Player::State::Failed) {
        if (!playback.wantsServer) openStream(true, playback.last);
        else {
            playback.failed = true;
            player.close();
        }
    }
}

// ---- sterowanie ----
std::string clockTime(double seconds) {
    int s = static_cast<int>(seconds);
    char out[24];
    if (s >= 3600) snprintf(out, sizeof(out), "%d:%02d:%02d", s / 3600, s / 60 % 60, s % 60);
    else snprintf(out, sizeof(out), "%d:%02d", s / 60, s % 60);
    return out;
}

void playerKey(Key key) {
    if (key == Key::B) {
        stopPlayback();
        return;
    }
    if (playback.failed) return;
    playback.osdUntil = SDL_GetTicks() + 5000;
    if (key == Key::A) player.togglePause();
    else if (key == Key::Left) player.seek(-10);
    else if (key == Key::Right) player.seek(10);
    else if (key == Key::L) player.seek(-60);
    else if (key == Key::R) player.seek(60);
    else if (key == Key::Y) player.cycleAudio();
    else if (key == Key::X) player.cycleSubtitles();
}

void open(const Item& item) {
    if (item.type == "SignOut") signOut();
    else if (item.type == "Saver") {
        saverEnabled = !saverEnabled;
        save();
        loadScreen(stack.back());
    }
    else if (item.type == "Language") {
        i18n::next();
        save();
        showHome();
    }
    else if (item.type == "CollectionFolder" || item.type == "BoxSet" || item.type == "Folder" || item.type == "UserView") push(Kind::Grid, item);
    else if (item.type == "Episode") play(item, false);
    else push(Kind::Detail, item);
}

void loginKey(Key key) {
    if (!quick.code.empty()) {
        if (key == Key::A || key == Key::B) quick.code.clear();
        return;
    }
    if (key == Key::Up) field = std::max(0, field - 1);
    if (key == Key::Down) field = std::min(5, field + 1);
    if (key != Key::A) return;
    if (field == 0) platform::keyboard(T("Serwer"), address, false);
    else if (field == 1) platform::keyboard(T("Nazwa użytkownika"), user, false);
    else if (field == 2) platform::keyboard(T("Hasło"), password, true);
    else if (field == 5) {
        i18n::next();
        message.clear();
        save();
    } else if (worker->idle()) field == 4 ? startQuick() : signIn();
}

constexpr int COLUMNS = 6;

void screenKey(Key key) {
    Screen& s = *stack.back();
    if (s.kind == Kind::Login) return loginKey(key);
    if (key == Key::B) {
        if (stack.size() > 1) stack.pop_back();
        return;
    }
    if (s.failed) {
        if (key == Key::A) loadScreen(stack.back());
        return;
    }
    if (s.kind == Kind::Grid) {
        int count = static_cast<int>(s.items.size()), index = s.row * COLUMNS + s.col;
        if (key == Key::Left) index = std::max(0, index - 1);
        if (key == Key::Right) index = std::min(count - 1, index + 1);
        if (key == Key::Up && index >= COLUMNS) index -= COLUMNS;
        if (key == Key::Down) index = std::min(count - 1, index + COLUMNS);
        if (index < 0) return;
        s.row = index / COLUMNS;
        s.col = index % COLUMNS;
        if (key == Key::A && index < count) open(s.items[index]);
        else if (!s.loading && count < s.total && index >= count - COLUMNS * 2) loadScreen(stack.back());
        return;
    }
    if (s.kind == Kind::Detail && s.item.type != "Series") {
        bool resumable = s.item.position > 0;
        if (key == Key::Left) s.col = 0;
        if (key == Key::Right && resumable) s.col = 1;
        if (key == Key::A && !s.loading) play(s.item, !resumable || s.col == 1);
        return;
    }
    if (s.rows.empty()) return;
    if (key == Key::Up) s.row = std::max(0, s.row - 1);
    if (key == Key::Down) s.row = std::min(static_cast<int>(s.rows.size()) - 1, s.row + 1);
    Row& row = s.rows[s.row];
    int last = static_cast<int>(row.items.size()) - 1;
    if (key == Key::Left) row.scroll = std::max(0, row.scroll - 1);
    if (key == Key::Right) row.scroll = std::min(last, row.scroll + 1);
    // row.scroll to zaznaczona pozycja w rzędzie.
    if (key == Key::A && last >= 0) {
        Item chosen = row.items[std::min(row.scroll, last)];
        open(chosen);
    }
}

// ---- rysowanie ----
void button(const std::string& label, float x, float y, float w, bool focused) {
    gfx::rect(x, y, w, 52, focused ? BUTTON : PANEL);
    if (focused) gfx::frame(x, y, w, 52, 3, WHITE);
    gfx::text(label, x + (w - gfx::textWidth(label, 22)) / 2, y + 12, 22, WHITE, w - 16);
}

void card(const Item& item, float x, float y, float w, float h, bool focused, bool wide) {
    gfx::rect(x, y, w, h, PANEL);
    bool tile = item.type == "SignOut" || item.type == "Language" || item.type == "Saver";
    if (!tile) {
        const Texture* t = poster(item.thumbId.empty() ? item.id : item.thumbId, wide ? 500 : 300);
        if (t && t->id) gfx::image(*t, x, y, w, h);
    }
    if (tile) gfx::text(item.name, x + (w - gfx::textWidth(item.name, 24)) / 2, y + h / 2 - 16, 24, WHITE, w);
    if (item.position > 0 && item.runtime > 0) {
        gfx::rect(x + 8, y + h - 12, w - 16, 5, Color{255, 255, 255, 100});
        gfx::rect(x + 8, y + h - 12, (w - 16) * std::min(1.0, static_cast<double>(item.position) / item.runtime), 5, ACCENT);
    }
    if (focused) gfx::frame(x, y, w, h, 4, WHITE);
    std::string label = item.type == "Episode" ? std::to_string(item.episode) + ". " + item.name : item.name;
    if (!tile) gfx::text(label, x, y + h + 8, 18, focused ? WHITE : MUTED, w);
}

void drawRows(Screen& s, float top) {
    float y = top;
    for (int r = s.row; r < static_cast<int>(s.rows.size()) && y < gfx::H; ++r) {
        Row& row = s.rows[r];
        float w = row.wide ? 270 : 160, h = row.wide ? 152 : 240;
        gfx::text(row.title, 48, y, 26, WHITE);
        int selected = std::min(row.scroll, static_cast<int>(row.items.size()) - 1);
        int visible = static_cast<int>((gfx::W - 96) / (w + 18));
        int first = std::max(0, selected - visible + 1);
        for (int i = first; i < static_cast<int>(row.items.size()) && i <= first + visible; ++i)
            card(row.items[i], 48 + (i - first) * (w + 18), y + 44, w, h, r == s.row && i == selected, row.wide);
        y += h + 96;
    }
}

void draw() {
    gfx::rect(0, 0, gfx::W, gfx::H, BG);
    gfx::gradient(0, 0, gfx::W, 260, Color{35, 134, 127, 90}, Color{11, 18, 23, 0});
    Screen& s = *stack.back();
    if (s.kind == Kind::Login && !quick.code.empty()) {
        std::string title = T("Zaloguj kodem"), code = quick.code.size() == 6 ? quick.code.substr(0, 3) + " " + quick.code.substr(3) : quick.code;
        gfx::text(title, (gfx::W - gfx::textWidth(title, 34)) / 2, 130, 34, WHITE);
        gfx::text(code, (gfx::W - gfx::textWidth(code, 96)) / 2, 210, 96, ACCENT);
        gfx::wrapped(T("Wpisz ten kod w panelu serwera Kinora: Urządzenia → Szybkie logowanie. W Jellyfin: profil → Quick Connect."), 340, 360, 22, MUTED, 600, 4);
        button(T("Anuluj"), 490, 500, 300, true);
    } else if (s.kind == Kind::Login) {
        gfx::text("KINORA", (gfx::W - gfx::textWidth("KINORA", 56)) / 2, 70, 56, WHITE);
        const std::string values[] = {address, user, std::string(password.size(), '*')};
        const std::string hints[] = {T("Serwer"), T("Nazwa użytkownika"), T("Hasło")};
        for (int i = 0; i < 3; ++i) {
            float y = 180 + i * 76;
            gfx::rect(390, y, 500, 58, PANEL);
            if (field == i) gfx::frame(390, y, 500, 58, 3, ACCENT);
            gfx::text(values[i].empty() ? hints[i] : values[i], 410, y + 15, 22, values[i].empty() ? MUTED : WHITE, 460);
        }
        button(T("Zaloguj się"), 390, 410, 500, field == 3);
        button(T("Zaloguj kodem"), 390, 474, 500, field == 4);
        button(T("Język: {0}", i18n::name()), 390, 538, 500, field == 5);
        gfx::text(message, (gfx::W - gfx::textWidth(message, 20)) / 2, 612, 20, ERROR_COLOR);
    } else if (s.failed) {
        std::string error = T("Nie można połączyć z serwerem");
        gfx::text(error, (gfx::W - gfx::textWidth(error, 28)) / 2, 280, 28, WHITE);
        button(T("Spróbuj ponownie"), 490, 350, 300, true);
    } else if (s.kind == Kind::Home) {
        gfx::text("KINORA", 48, 24, 34, ACCENT);
        drawRows(s, 90);
    } else if (s.kind == Kind::Grid) {
        gfx::text(s.item.name, 48, 24, 34, WHITE);
        int firstRow = std::max(0, s.row - 1);
        for (int i = firstRow * COLUMNS; i < static_cast<int>(s.items.size()); ++i) {
            float y = 90 + (i / COLUMNS - firstRow) * 290;
            if (y > gfx::H) break;
            card(s.items[i], 48 + (i % COLUMNS) * 200, y, 170, 250, i == s.row * COLUMNS + s.col, false);
        }
        if (s.items.empty() && !s.loading) gfx::text(T("Nic tu jeszcze nie ma"), 48, 100, 24, MUTED);
    } else if (s.item.type == "Series") {
        gfx::text(s.item.name, 48, 24, 40, WHITE);
        gfx::wrapped(s.item.overview, 48, 84, 18, MUTED, 900, 3);
        drawRows(s, 180);
    } else {
        const Texture* t = poster(s.item.id, 400);
        if (t && t->id) gfx::image(*t, 48, 80, 320, 480);
        gfx::text(s.item.name, 410, 90, 44, WHITE, 820);
        std::string facts = s.item.year ? std::to_string(s.item.year) : "";
        if (s.item.runtime) facts += "   " + std::to_string(s.item.runtime / 600000000) + " min";
        gfx::text(facts, 410, 160, 22, MUTED);
        gfx::wrapped(s.item.overview, 410, 210, 22, WHITE, 800, 7);
        if (s.item.position > 0) {
            button(T("Wznów od {0}", clockTime(s.item.position / 1e7)), 410, 480, 280, s.col == 0);
            button(T("Od początku"), 710, 480, 240, s.col == 1);
        } else button(T("Oglądaj"), 410, 480, 240, true);
    }
    if (s.loading) gfx::text("…", gfx::W - 70, 10, 44, ACCENT);
    gfx::gradient(0, gfx::H - 60, gfx::W, 60, Color{11, 18, 23, 0}, Color{11, 18, 23, 255});
    gfx::text(T("A wybierz   B wstecz   + wyjście"), 48, gfx::H - 32, 16, MUTED);
}

void drawPlayer() {
    gfx::rect(0, 0, gfx::W, gfx::H, Color{0, 0, 0});
    gfx::yield();
    player.draw();
    gfx::begin();
    const Item& item = playback.item;
    std::string title = item.type == "Episode" ? item.seriesName + " · " + item.name : item.name;
    if (playback.failed) {
        std::string error = T("Nie można odtworzyć tego pliku");
        gfx::text(error, (gfx::W - gfx::textWidth(error, 30)) / 2, 320, 30, WHITE);
        gfx::text("B", 632, 380, 30, ACCENT);
        return;
    }
    if (!playback.started) gfx::text("…", 620, 330, 56, ACCENT);
    if (SDL_GetTicks() > playback.osdUntil && !player.paused()) return;
    if (playback.wantsServer) title += " · " + T("Transkodowanie");
    gfx::gradient(0, gfx::H - 220, gfx::W, 220, Color{0, 0, 0, 0}, Color{0, 0, 0, 230});
    gfx::text(title, 48, gfx::H - 150, 28, WHITE, gfx::W - 96);
    double at = playback.last, total = item.runtime / 1e7;
    gfx::text(clockTime(at), 48, gfx::H - 102, 18, WHITE);
    gfx::rect(150, gfx::H - 92, 960, 6, Color{255, 255, 255, 90});
    if (total > 0) gfx::rect(150, gfx::H - 92, 960 * std::min(1.0, at / total), 6, ACCENT);
    gfx::text(clockTime(total), 1130, gfx::H - 102, 18, WHITE);
    std::string audio = player.audioName(), subtitle = player.subtitleName();
    std::string tracks = T("Dźwięk: {0}", audio.empty() ? "—" : audio) + "     " + T("Napisy: {0}", subtitle.empty() ? T("wyłączone") : subtitle);
    gfx::text(tracks, 48, gfx::H - 70, 18, MUTED, gfx::W - 96);
    gfx::text(T("A pauza   ←→ 10 s   L/R 60 s   Y dźwięk   X napisy   B wstecz"), 48, gfx::H - 36, 16, MUTED);
}
}  // namespace

int main(int, char**) {
    platform::init();
    SDL_Init(SDL_INIT_VIDEO | SDL_INIT_AUDIO | SDL_INIT_JOYSTICK);
    SDL_GL_SetAttribute(SDL_GL_CONTEXT_PROFILE_MASK, SDL_GL_CONTEXT_PROFILE_ES);
    SDL_GL_SetAttribute(SDL_GL_CONTEXT_MAJOR_VERSION, 2);
    SDL_Window* window = SDL_CreateWindow("Kinora", 0, 0, gfx::W, gfx::H, SDL_WINDOW_OPENGL);
    SDL_GLContext context = window ? SDL_GL_CreateContext(window) : nullptr;
    if (!context) {
        SDL_Log("Kinora: %s", SDL_GetError());
        return 1;
    }
    SDL_GL_SetSwapInterval(1);
    SDL_Joystick* pad = SDL_JoystickOpen(0);
    TTF_Init();
    IMG_Init(IMG_INIT_JPG | IMG_INIT_PNG);
    curl_global_init(CURL_GLOBAL_DEFAULT);
    gfx::init();
    i18n::setLanguage(platform::systemLanguage());
    worker.reset(new Worker());
    artist.reset(new Worker());
    load();
    address = api.server;
    if (api.token.empty()) showLogin();
    else showHome();

#ifndef __SWITCH__
    // Test: KINORA_SCRIPT to kroki "klawisz" albo "shot:plik", wykonywane po kolei, gdy nic się nie wczytuje.
    std::deque<std::string> script;
    if (const char* steps = getenv("KINORA_SCRIPT")) {
        std::string all = steps;
        for (size_t at = 0; at < all.size();) {
            size_t end = all.find(',', at);
            if (end == std::string::npos) end = all.size();
            script.push_back(all.substr(at, end - at));
            at = end + 1;
        }
    }
    Uint32 nextStep = 0;
    if (const char* seconds = getenv("KINORA_SAVER")) saver.delay = static_cast<Uint32>(atoi(seconds)) * 1000;
#endif
    saver.last = saver.busyUntil = SDL_GetTicks();

    auto handle = [](Key key) {
        if (key == Key::None || wake()) return;
        if (key == Key::Plus) running = false;
        else if (playback.active) playerKey(key);
        else screenKey(key);
    };
    Key held = Key::None;
    Uint32 repeatAt = 0;

#ifdef __SWITCH__
    while (running && appletMainLoop()) {
#else
    while (running) {
#endif
        SDL_Event event;
        while (SDL_PollEvent(&event)) {
            if (event.type == SDL_QUIT) running = false;
            if (event.type == SDL_FINGERDOWN) wake();
            Key key = platform::keyFor(event);
            if (key != Key::None) {
                handle(key);
                held = key == Key::Up || key == Key::Down || key == Key::Left || key == Key::Right ? key : Key::None;
                repeatAt = SDL_GetTicks() + 400;
            }
            if (event.type == SDL_JOYBUTTONUP || event.type == SDL_KEYUP) held = Key::None;
        }
        if (held != Key::None && SDL_GetTicks() > repeatAt) {
            handle(held);
            repeatAt = SDL_GetTicks() + 120;
        }
        worker->deliver();
        artist->deliver();
        updatePlayback();
        updateQuick();
        // Buforowanie i wczytywanie to też odtwarzanie; pauza i błąd już nie.
        updateSaver(!quick.code.empty() || (playback.active && !playback.failed && !(playback.started && player.paused())));

        gfx::begin();
        if (saver.visible) drawSaver();
        else if (playback.active) drawPlayer();
        else draw();

#ifndef __SWITCH__
        if (getenv("KINORA_SCRIPT") && SDL_GetTicks() > nextStep && worker->idle() && artist->idle()) {
            if (script.empty()) running = false;
            else {
                std::string step = script.front();
                script.pop_front();
                nextStep = SDL_GetTicks() + 500;
                const std::map<std::string, Key> keys = {{"up", Key::Up}, {"down", Key::Down}, {"left", Key::Left}, {"right", Key::Right},
                                                         {"a", Key::A}, {"b", Key::B}, {"x", Key::X}, {"y", Key::Y}};
                if (step.rfind("shot:", 0) == 0) gfx::save(step.substr(5));
                else if (step == "wait") nextStep = SDL_GetTicks() + 3000;
                else if (step == "idle") nextStep = SDL_GetTicks() + 6000;
                else if (step.rfind("saver:", 0) == 0) {
                    if ((step == "saver:on") != saver.visible) {
                        SDL_Log("Kinora: wygaszacz nie tak, jak oczekiwano (%s)", step.c_str());
                        std::exit(3);
                    }
                }
                else if (keys.count(step)) handle(keys.at(step));
            }
        }
#endif
        SDL_GL_SwapWindow(window);
    }

    stopPlayback();
    worker.reset();
    artist.reset();
    for (auto& p : posters) gfx::release(p.second);
    curl_global_cleanup();
    if (pad) SDL_JoystickClose(pad);
    SDL_GL_DeleteContext(context);
    SDL_DestroyWindow(window);
    TTF_Quit();
    IMG_Quit();
    SDL_Quit();
    platform::shutdown();
    return 0;
}
