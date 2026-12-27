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
#include "update.h"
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
    int scroll = 0;  // zaznaczona pozycja
    int first = 0;   // pierwsza widoczna
};

enum class Kind { Login, Home, Grid, Detail, Settings };

struct Screen {
    Kind kind;
    Item item;                // biblioteka, film albo serial
    std::vector<Row> rows;    // start i serial
    std::vector<Item> items;  // siatka
    int row = 0, col = 0, total = 0;
    int top = 0;  // pierwszy widoczny rząd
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
// Procent; 0: taka, jak w ustawieniach konsoli. Podświetlenie kończy się na 100, a powyżej rozjaśniamy obraz filmu.
int brightness = 0;
std::string brightnessName() { return T("Jasność: {0}", brightness ? std::to_string(brightness) + "%" : T("z konsoli")); }

// ---- aktualizacja ----
enum class Notice { None, Checking, Offer, Loading, Failed, CheckFailed, Current, Restart };
struct Upgrade {
    Notice notice = Notice::None;
    update::Release release;
    int skipped = 0;  // tej wersji użytkownik nie chciał; nowsza znowu się pokaże
    int col = 0;
    std::string file;
    std::atomic<int> percent{0};
    std::atomic<bool> cancel{false};
} upgrade;
std::unique_ptr<Worker> updater;  // osobny wątek, żeby GitHub nie wstrzymywał filmów

// ---- zapis logowania ----
Uint32 saveAt = 0;  // zapis chwilę po ostatniej zmianie, a nie przy każdym kroku
std::string settingsFile() { return platform::dataDir() + "/settings.json"; }
void save() {
    saveAt = 0;
    player.keepBoost();
    std::ofstream(settingsFile()) << json{{"server", api.server}, {"token", api.token}, {"userId", api.userId}, {"deviceId", api.deviceId}, {"language", i18n::language()}, {"saver", saverEnabled}, {"skippedUpdate", upgrade.skipped}, {"boost", player.boost()}, {"brightness", brightness}}.dump();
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
        player.setBoost(j.value("boost", 100));
        brightness = std::max(0, std::min(150, j.value("brightness", 0)));
        platform::brightness(std::min(100, brightness));
        upgrade.skipped = j.value("skippedUpdate", 0);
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
            add(T("Biblioteki"), views, true);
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

// ---- ustawienia ----
std::vector<Item> settingsItems() {
    std::vector<Item> items;
    auto add = [&items](const char* type, const std::string& name) {
        Item item;
        item.type = type;
        item.name = name;
        items.push_back(item);
    };
    add("Language", T("Język: {0}", i18n::name()));
    add("Brightness", brightnessName());
    add("Saver", T("Wygaszacz: {0}", saverEnabled ? T("wł.") : T("wył.")));
    if (update::available()) add("Version", T("Wersja {0}", "0.1." + std::to_string(update::build())));
    add("SignOut", T("Wyloguj"));
    return items;
}
void openSettings() {
    auto screen = std::make_shared<Screen>();
    screen->kind = Kind::Settings;
    stack.push_back(screen);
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

// Przy starcie po cichu; „asked”: ktoś wybrał kafelek z wersją i czeka na odpowiedź.
void checkUpdate(bool asked) {
    if (!update::available() || !updater->idle()) return;
    if (asked) upgrade.notice = Notice::Checking;
    updater->post([asked]() -> Worker::Done {
        try {
            update::Release release = update::check();
            return [release, asked] {
                if (asked && upgrade.notice != Notice::Checking) return;  // zamknięto w trakcie
                bool offer = release.build && (asked || release.build != upgrade.skipped);
                upgrade.release = release;
                upgrade.col = 0;
                upgrade.notice = offer ? Notice::Offer : asked ? Notice::Current : Notice::None;
            };
        } catch (const HttpError&) {
            return [asked] {
                if (asked && upgrade.notice == Notice::Checking) upgrade.notice = Notice::CheckFailed;
            };
        }
    });
}

void installUpdate() {
    if (!updater->idle()) return;
    upgrade.notice = Notice::Loading;
    upgrade.percent = 0;
    upgrade.cancel = false;
    update::Release release = upgrade.release;
    std::string file = upgrade.file;
    updater->post([release, file]() -> Worker::Done {
        bool done = update::install(release, file, upgrade.percent, upgrade.cancel);
        return [done, file] {
            if (!done) {
                upgrade.col = 0;
                upgrade.notice = upgrade.cancel ? Notice::None : Notice::Failed;
            } else if (platform::startNext(file)) running = false;
            else upgrade.notice = Notice::Restart;
        };
    });
}

bool noticeButtons() { return upgrade.notice == Notice::Offer || upgrade.notice == Notice::Failed; }

void noticeKey(Key key) {
    if (noticeButtons() && key == Key::Left) upgrade.col = 0;
    if (noticeButtons() && key == Key::Right) upgrade.col = 1;
    if (key != Key::A && key != Key::B) return;
    if (upgrade.notice == Notice::Restart) running = false;
    else if (upgrade.notice == Notice::Loading) upgrade.cancel = true;
    else if (noticeButtons() && key == Key::A && upgrade.col == 0) installUpdate();
    else {
        if (noticeButtons()) {
            upgrade.skipped = upgrade.release.build;
            save();
        }
        upgrade.notice = Notice::None;
    }
}

// ---- odtwarzanie ----
struct Playback {
    bool active = false, started = false, failed = false, wantsServer = false;
    Item item;
    std::string session;
    Uint32 osdUntil = 0, reportAt = 0;
    double last = 0;
} playback;

bool noticeVisible() { return upgrade.notice != Notice::None && !playback.active && quick.code.empty(); }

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

void boost(int percent) {
    player.setBoost(percent);
    playback.osdUntil = SDL_GetTicks() + 5000;
    saveAt = SDL_GetTicks() + 1000;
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
    else if (key == Key::Up) boost(player.boost() + 5);
    else if (key == Key::Down) boost(player.boost() - 5);
    else if (key == Key::L) player.seek(-60);
    else if (key == Key::R) player.seek(60);
    else if (key == Key::Y) player.cycleAudio();
    else if (key == Key::X) player.cycleSubtitles();
}

void open(const Item& item) {
    if (item.type == "SignOut") signOut();
    else if (item.type == "Version") checkUpdate(true);
    else if (item.type == "Brightness") {
        brightness = brightness == 0 ? 150 : brightness > 100 ? brightness - 25 : brightness > 20 ? brightness - 20 : 0;
        platform::brightness(std::min(100, brightness));
        save();
    }
    else if (item.type == "Saver") {
        saverEnabled = !saverEnabled;
        save();
    }
    else if (item.type == "Language") {
        i18n::next();
        save();
        loadScreen(stack.front());  // nazwy rzędów na starcie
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
    if (s.kind == Kind::Settings) {
        std::vector<Item> items = settingsItems();
        int last = static_cast<int>(items.size()) - 1;
        if (key == Key::Up) s.row = std::max(0, s.row - 1);
        if (key == Key::Down) s.row = std::min(last, s.row + 1);
        if (key == Key::A) open(items[std::min(s.row, last)]);
        return;
    }
    if (s.kind == Kind::Home) {  // s.col == 1: zaznaczona zębatka nad rzędami
        if (key == Key::X || (s.col && key == Key::A)) return openSettings();
        if (key == Key::Up && (s.failed || s.rows.empty() || s.row == 0)) s.col = 1;
        if (s.col) {
            if (key == Key::Down) s.col = 0;
            return;
        }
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

// ---- dotyk ----
// Rysowanie zgłasza miejsca, które można dotknąć; ostatnie leży na wierzchu.
struct Zone {
    float x, y, w, h;
    std::function<void()> tap;
};
std::vector<Zone> zones;

struct Touch {
    bool used = false;  // ostatnio palec, a nie pad: widać przyciski ekranowe
    bool down = false, moved = false, ignore = false, scrubbing = false;
    bool swiping = false;  // przewijanie palcem po obrazie, a nie po pasku
    double from = 0;
    enum { None, Light, Volume } dial = None;  // palec w górę i w dół: po lewej jasność, po prawej głośność
    bool fast = false;                         // przytrzymany palec: film dwa razy szybciej
    Uint32 downAt = 0, tapAt = 0;
    SDL_FingerID finger = 0;
    float startX = 0, startY = 0, x = 0, y = 0;
    Uint32 at = 0, frame = 0;
    // Przesuwana lista: 1 rząd w bok, 2 ekran w górę i w dół. offset to przesunięcie w pikselach, od -krok do 0.
    int axis = 0, row = 0;
    std::weak_ptr<Screen> screen;
    float offset = 0, speed = 0;
} touch;
double scrubTo = 0;

float rowWidth(const Row& row) { return row.wide ? 288 : 178; }
float rowHeight(const Row& row) { return (row.wide ? 152 : 240) + 96; }
int perRow(const Row& row) { return static_cast<int>((gfx::W - 96) / rowWidth(row)); }
float rowsTop(const Screen& s) { return s.kind == Kind::Home ? 90 : 180; }

// Po przycisku widok idzie za zaznaczeniem.
void follow(Screen& s) {
    touch.axis = 0;
    touch.offset = 0;
    if (s.kind == Kind::Grid) s.top = std::max(0, s.row - 1);
    else {
        s.top = s.row;
        if (s.row < static_cast<int>(s.rows.size())) s.rows[s.row].first = std::max(0, s.rows[s.row].scroll - perRow(s.rows[s.row]) + 1);
    }
}

float scrolled(const Screen& s, int axis, int row = 0) {
    return touch.axis == axis && touch.screen.lock().get() == &s && (axis == 2 || touch.row == row) ? touch.offset : 0;
}
float scrollStep(const Screen& s) {
    if (touch.axis == 1) return rowWidth(s.rows[touch.row]);
    return s.kind == Kind::Grid ? 290 : rowHeight(s.rows[s.top]);
}
bool canShift(const Screen& s, int direction) {
    if (touch.axis == 1) {
        const Row& row = s.rows[touch.row];
        int next = row.first + direction;
        return next >= 0 && next <= static_cast<int>(row.items.size()) - perRow(row);
    }
    int count = static_cast<int>(s.items.size());
    int last = (count + COLUMNS - 1) / COLUMNS - 2;
    if (s.kind != Kind::Grid) {
        // Dalej nie ma po co: ostatni rząd widać już w całości.
        last = static_cast<int>(s.rows.size()) - 1;
        for (float left = gfx::H - 30 - rowsTop(s); last > 0 && (left -= rowHeight(s.rows[last])) >= rowHeight(s.rows[last - 1]);) --last;
    }
    return s.top + direction >= 0 && s.top + direction <= last;
}
void shift(Screen& s, int direction) {
    if (touch.axis == 1) {
        s.rows[touch.row].first += direction;
        return;
    }
    s.top += direction;
    int count = static_cast<int>(s.items.size());
    if (s.kind == Kind::Grid && !s.loading && count < s.total && (s.top + 4) * COLUMNS >= count) loadScreen(stack.back());
}
void scrollBy(Screen& s, float amount) {
    touch.offset += amount;
    while (touch.offset > 0 && canShift(s, -1)) {
        shift(s, -1);
        touch.offset -= scrollStep(s);
    }
    while (touch.offset < 0 && canShift(s, 1) && touch.offset <= -scrollStep(s)) {
        touch.offset += scrollStep(s);
        shift(s, 1);
    }
    if (touch.offset > 0 || !canShift(s, 1)) touch.offset = touch.speed = 0;
}
// Ekran, który da się teraz przesuwać; nic, gdy w międzyczasie się zmienił.
std::shared_ptr<Screen> scrolling() {
    auto s = touch.axis ? touch.screen.lock() : nullptr;
    bool valid = s && !playback.active && !stack.empty() && s == stack.back() &&
                 (s->kind == Kind::Grid ? touch.axis == 2 : (touch.axis == 1 ? touch.row : s->top) < static_cast<int>(s->rows.size()));
    if (!valid) touch.axis = 0;
    return valid ? s : nullptr;
}
// Po puszczeniu lista jedzie jeszcze chwilę i zatrzymuje się równo z kafelkiem.
void updateTouch() {
    Uint32 now = SDL_GetTicks();
    float passed = std::min<Uint32>(now - touch.frame, 50);
    touch.frame = now;
    auto s = scrolling();
    if (!s || touch.down) return;
    if (std::fabs(touch.speed) > 0.1f) {
        scrollBy(*s, touch.speed * passed);
        touch.speed *= std::pow(0.996f, passed);
        return;
    }
    float step = scrollStep(*s), target = touch.offset < -step / 2 ? -step : 0;
    touch.offset += (target - touch.offset) * 0.3f;
    if (std::fabs(target - touch.offset) > 1) return;
    if (target < 0) shift(*s, 1);
    touch.offset = 0;
    touch.axis = 0;
}

double filmLength() { return playback.item.runtime / 1e7; }
bool osdVisible() { return touch.scrubbing || player.paused() || SDL_GetTicks() <= playback.osdUntil; }
void scrub() {
    // Po obrazie: cała szerokość ekranu to 2 minuty, więc łatwo trafić w scenę.
    if (touch.swiping) scrubTo = std::max(0.0, std::min(filmLength() - 1, touch.from + (touch.x - touch.startX) * 120.0 / gfx::W));
    else scrubTo = filmLength() * std::max(0.0f, std::min(1.0f, (touch.x - 150) / 960));
    playback.osdUntil = SDL_GetTicks() + 5000;
}

bool filmReady() { return playback.active && !playback.failed && playback.started; }

void turnDial() {
    int value = static_cast<int>(std::lround(touch.from + (touch.startY - touch.y) * 150 / gfx::H));
    if (touch.dial == Touch::Volume) {
        player.setBoost(value);
        return;
    }
    value = std::max(5, std::min(150, value));
    if (value == brightness) return;
    if (std::min(100, value) != std::min(100, brightness) || !brightness) platform::brightness(std::min(100, value));
    brightness = value;
}

// Palec leży nieruchomo na filmie. Przyciski na dole się nie liczą.
void updateHold() {
    if (!touch.down || touch.moved || touch.ignore || touch.fast || touch.scrubbing || !filmReady() || player.paused()) return;
    if (SDL_GetTicks() - touch.downAt < 400 || (osdVisible() && touch.startY > gfx::H - 125)) return;
    touch.fast = true;
    player.setSpeed(2);
}

void fingerDown(const SDL_TouchFingerEvent& e) {
    if (touch.down) return;  // liczy się pierwszy palec
    bool moving = touch.axis && std::fabs(touch.speed) > 0.1f;
    touch.ignore = wake() || moving;  // dotknięcie jadącej listy tylko ją zatrzymuje
    touch.speed = 0;
    touch.used = touch.down = true;
    touch.dial = Touch::None;
    touch.fast = false;
    touch.downAt = SDL_GetTicks();
    touch.moved = touch.scrubbing = touch.swiping = false;
    touch.finger = e.fingerId;
    touch.x = touch.startX = e.x * gfx::W;
    touch.y = touch.startY = e.y * gfx::H;
    touch.at = SDL_GetTicks();
    if (!touch.ignore && playback.active && !playback.failed && playback.started && osdVisible() && filmLength() > 0 &&
        touch.x > 120 && touch.x < 1140 && touch.y > gfx::H - 125 && touch.y < gfx::H - 66) {
        touch.scrubbing = true;
        scrub();
    }
}

void startScroll() {
    touch.axis = 0;
    if (playback.active || stack.empty() || !quick.code.empty() || noticeVisible()) return;
    Screen& s = *stack.back();
    float dx = std::fabs(touch.x - touch.startX), dy = std::fabs(touch.y - touch.startY);
    if (s.failed || (s.kind == Kind::Grid ? s.items.empty() : s.rows.empty())) return;
    s.top = std::min(s.top, s.kind == Kind::Grid ? s.top : static_cast<int>(s.rows.size()) - 1);
    touch.screen = stack.back();
    touch.offset = 0;
    if (dy >= dx) {
        touch.axis = 2;
        return;
    }
    if (s.kind == Kind::Grid) return;
    float y = rowsTop(s);
    for (int r = s.top; r < static_cast<int>(s.rows.size()); ++r) {
        float next = y + rowHeight(s.rows[r]);
        if (touch.startY >= y && touch.startY < next) {
            touch.axis = 1;
            touch.row = r;
            return;
        }
        y = next;
    }
}

void fingerMotion(const SDL_TouchFingerEvent& e) {
    if (!touch.down || e.fingerId != touch.finger) return;
    saver.last = SDL_GetTicks();
    float x = e.x * gfx::W, y = e.y * gfx::H, dx = x - touch.x, dy = y - touch.y;
    touch.x = x;
    touch.y = y;
    if (touch.fast) return;
    if (touch.dial) return turnDial();
    if (touch.scrubbing) return scrub();
    if (!touch.moved) {
        dx = x - touch.startX;
        dy = y - touch.startY;
        if (std::max(std::fabs(dx), std::fabs(dy)) < 18) return;
        touch.moved = true;
        if (!touch.ignore && playback.active && !playback.failed && playback.started && filmLength() > 0 && std::fabs(dx) > std::fabs(dy)) {
            touch.scrubbing = touch.swiping = true;
            touch.startX = touch.x;  // bez skoku o drogę, po której uznaliśmy to za przesunięcie
            touch.from = playback.last;
            return scrub();
        }
        if (!touch.ignore && filmReady()) {
            touch.dial = touch.startX < gfx::W / 2 ? Touch::Light : Touch::Volume;
            touch.from = touch.dial == Touch::Volume ? player.boost() : brightness ? brightness : platform::currentBrightness();
            touch.startY = touch.y;
            return;
        }
        startScroll();
    }
    auto s = scrolling();
    if (!s) return;
    Uint32 now = SDL_GetTicks();
    float amount = touch.axis == 1 ? dx : dy, speed = amount / std::max<Uint32>(8, now - touch.at);
    touch.at = now;
    touch.speed = std::max(-3.0f, std::min(3.0f, touch.speed * 0.6f + speed * 0.4f));
    scrollBy(*s, amount);
}

void fingerUp(const SDL_TouchFingerEvent& e) {
    if (!touch.down || e.fingerId != touch.finger) return;
    touch.down = false;
    if (touch.fast) {
        touch.fast = false;
        player.setSpeed(1);
        return;
    }
    if (touch.dial) {
        touch.dial = Touch::None;
        save();
        return;
    }
    if (touch.scrubbing) {
        touch.scrubbing = false;
        if (!playback.active || playback.failed) return;
        player.seek(scrubTo - playback.last);
        playback.last = scrubTo;
        return;
    }
    if (SDL_GetTicks() - touch.at > 80) touch.speed = 0;  // palec zatrzymał się przed puszczeniem
    if (touch.moved || touch.ignore) return;
    for (size_t i = zones.size(); i-- > 0;) {
        const Zone& z = zones[i];
        if (touch.x < z.x || touch.x > z.x + z.w || touch.y < z.y || touch.y > z.y + z.h) continue;
        auto tap = z.tap;  // dotknięcie może zmienić ekran
        tap();
        return;
    }
}

// ---- rysowanie ----
void button(const std::string& label, float x, float y, float w, bool focused, std::function<void()> tap = nullptr) {
    gfx::rect(x, y, w, 52, focused ? BUTTON : PANEL);
    if (focused) gfx::frame(x, y, w, 52, 3, WHITE);
    gfx::text(label, x + (w - std::min<float>(gfx::textWidth(label, 22), w - 16)) / 2, y + 12, 22, WHITE, w - 16);
    if (tap) zones.push_back({x, y, w, 52, std::move(tap)});
}

// Zębatka rysowana w kodzie, bo czcionka konsoli nie musi jej mieć.
const Texture& gear() {
    static Texture texture;
    if (texture.id) return texture;
    constexpr int SIZE = 72, SUB = 4;
    SDL_Surface* surface = SDL_CreateRGBSurfaceWithFormat(0, SIZE, SIZE, 32, SDL_PIXELFORMAT_ABGR8888);
    if (!surface) return texture;
    for (int y = 0; y < SIZE; ++y) {
        for (int x = 0; x < SIZE; ++x) {
            int inside = 0;
            for (int i = 0; i < SUB * SUB; ++i) {
                float dx = x + (i % SUB + 0.5f) / SUB - SIZE / 2.0f, dy = y + (i / SUB + 0.5f) / SUB - SIZE / 2.0f;
                float radius = std::sqrt(dx * dx + dy * dy) / (SIZE / 2.0f);
                bool tooth = std::cos(std::atan2(dy, dx) * 8) > 0;
                inside += radius > 0.34f && radius < (tooth ? 0.96f : 0.74f);
            }
            Uint8* pixel = static_cast<Uint8*>(surface->pixels) + y * surface->pitch + x * 4;
            pixel[0] = pixel[1] = pixel[2] = 255;
            pixel[3] = static_cast<Uint8>(inside * 255 / (SUB * SUB));
        }
    }
    texture = gfx::upload(surface);
    SDL_FreeSurface(surface);
    return texture;
}

void card(const Item& item, float x, float y, float w, float h, bool focused, bool wide) {
    gfx::rect(x, y, w, h, PANEL);
    const Texture* t = poster(item.thumbId.empty() ? item.id : item.thumbId, wide ? 500 : 300);
    if (t && t->id) gfx::image(*t, x, y, w, h);
    if (item.position > 0 && item.runtime > 0) {
        gfx::rect(x + 8, y + h - 12, w - 16, 5, Color{255, 255, 255, 100});
        gfx::rect(x + 8, y + h - 12, (w - 16) * std::min(1.0, static_cast<double>(item.position) / item.runtime), 5, ACCENT);
    }
    if (focused) gfx::frame(x, y, w, h, 4, WHITE);
    std::string label = item.type == "Episode" ? std::to_string(item.episode) + ". " + item.name : item.name;
    gfx::text(label, x, y + h + 8, 18, focused ? WHITE : MUTED, w);
}

// Nagłówek nad przewijaną treścią: to samo tło, żeby kafelki chowały się pod nim.
void cover(const Screen& s, float height) {
    if (scrolled(s, 2) == 0) return;
    gfx::rect(0, 0, gfx::W, height, BG);
    float left = 1 - height / 260;
    gfx::gradient(0, 0, gfx::W, height, Color{35, 134, 127, 90},
                  Color{static_cast<Uint8>(11 + 24 * left), static_cast<Uint8>(18 + 116 * left), static_cast<Uint8>(23 + 104 * left), static_cast<Uint8>(90 * left)});
}

void drawRows(Screen& s) {
    std::shared_ptr<Screen> screen = stack.back();
    s.top = std::max(0, std::min(s.top, static_cast<int>(s.rows.size()) - 1));
    float y = rowsTop(s) + scrolled(s, 2);
    for (int r = s.top; r < static_cast<int>(s.rows.size()) && y < gfx::H; ++r) {
        Row& row = s.rows[r];
        float w = row.wide ? 270 : 160, h = row.wide ? 152 : 240;
        gfx::text(row.title, 48, y, 26, WHITE);
        int selected = std::min(row.scroll, static_cast<int>(row.items.size()) - 1);
        float x = 48 + scrolled(s, 1, r);
        for (int i = row.first; i < static_cast<int>(row.items.size()) && x < gfx::W; ++i, x += w + 18) {
            card(row.items[i], x, y + 44, w, h, r == s.row && i == selected && !(s.kind == Kind::Home && s.col), row.wide);
            Item item = row.items[i];
            zones.push_back({x, y + 44, w, h + 34, [screen, item, r, i] {
                if (r >= static_cast<int>(screen->rows.size())) return;
                screen->row = r;
                screen->col = 0;
                screen->rows[r].scroll = i;
                open(item);
            }});
        }
        y += h + 96;
    }
}

void draw() {
    std::shared_ptr<Screen> screen = stack.back();
    auto press = [screen](int col) {
        return [screen, col] {
            screen->col = col;
            screenKey(Key::A);
        };
    };
    auto choose = [](int number) {
        return [number] {
            field = number;
            loginKey(Key::A);
        };
    };
    gfx::rect(0, 0, gfx::W, gfx::H, BG);
    gfx::gradient(0, 0, gfx::W, 260, Color{35, 134, 127, 90}, Color{11, 18, 23, 0});
    Screen& s = *stack.back();
    if (s.kind == Kind::Login && !quick.code.empty()) {
        std::string title = T("Zaloguj kodem"), code = quick.code.size() == 6 ? quick.code.substr(0, 3) + " " + quick.code.substr(3) : quick.code;
        gfx::text(title, (gfx::W - gfx::textWidth(title, 34)) / 2, 130, 34, WHITE);
        gfx::text(code, (gfx::W - gfx::textWidth(code, 96)) / 2, 210, 96, ACCENT);
        gfx::wrapped(T("Wpisz ten kod w panelu serwera Kinora: Urządzenia → Szybkie logowanie. W Jellyfin: profil → Quick Connect."), 340, 360, 22, MUTED, 600, 4);
        button(T("Anuluj"), 490, 500, 300, true, [] { quick.code.clear(); });
    } else if (s.kind == Kind::Login) {
        gfx::text("KINORA", (gfx::W - gfx::textWidth("KINORA", 56)) / 2, 70, 56, WHITE);
        const std::string values[] = {address, user, std::string(password.size(), '*')};
        const std::string hints[] = {T("Serwer"), T("Nazwa użytkownika"), T("Hasło")};
        for (int i = 0; i < 3; ++i) {
            float y = 180 + i * 76;
            gfx::rect(390, y, 500, 58, PANEL);
            if (field == i) gfx::frame(390, y, 500, 58, 3, ACCENT);
            gfx::text(values[i].empty() ? hints[i] : values[i], 410, y + 15, 22, values[i].empty() ? MUTED : WHITE, 460);
            zones.push_back({390, y, 500, 58, choose(i)});
        }
        button(T("Zaloguj się"), 390, 410, 500, field == 3, choose(3));
        button(T("Zaloguj kodem"), 390, 474, 500, field == 4, choose(4));
        button(T("Język: {0}", i18n::name()), 390, 538, 500, field == 5, choose(5));
        gfx::text(message, (gfx::W - gfx::textWidth(message, 20)) / 2, 612, 20, ERROR_COLOR);
    } else if (s.failed) {
        std::string error = T("Nie można połączyć z serwerem");
        gfx::text(error, (gfx::W - gfx::textWidth(error, 28)) / 2, 280, 28, WHITE);
        button(T("Spróbuj ponownie"), 490, 350, 300, !s.col, press(0));
    } else if (s.kind == Kind::Home) {
        drawRows(s);
        cover(s, 84);
        gfx::text("KINORA", 48, 24, 34, ACCENT);
        if (s.rows.empty() && !s.loading) gfx::text(T("Nic tu jeszcze nie ma"), 48, 100, 24, MUTED);
    } else if (s.kind == Kind::Settings) {
        gfx::text(T("Ustawienia"), 48, 24, 34, WHITE);
        std::vector<Item> items = settingsItems();
        for (int i = 0; i < static_cast<int>(items.size()); ++i) {
            float y = 110 + i * 82;
            gfx::rect(48, y, 720, 66, i == s.row ? BUTTON : PANEL);
            if (i == s.row) gfx::frame(48, y, 720, 66, 3, WHITE);
            gfx::text(items[i].name, 72, y + 18, 24, WHITE, 400);
            if (items[i].type == "Version") {
                std::string check = T("Sprawdź aktualizacje");
                gfx::text(check, 744 - gfx::textWidth(check, 18), y + 23, 18, i == s.row ? WHITE : MUTED);
            }
            Item item = items[i];
            zones.push_back({48, y, 720, 66, [screen, item, i] {
                screen->row = i;
                open(item);
            }});
        }
    } else if (s.kind == Kind::Grid) {
        int firstRow = s.top;
        for (int i = firstRow * COLUMNS; i < static_cast<int>(s.items.size()); ++i) {
            float y = 90 + (i / COLUMNS - firstRow) * 290 + scrolled(s, 2);
            if (y > gfx::H) break;
            card(s.items[i], 48 + (i % COLUMNS) * 200, y, 170, 250, i == s.row * COLUMNS + s.col, false);
            Item item = s.items[i];
            zones.push_back({48.0f + (i % COLUMNS) * 200, y, 170, 284, [screen, item, i] {
                screen->row = i / COLUMNS;
                screen->col = i % COLUMNS;
                open(item);
            }});
        }
        cover(s, 84);
        gfx::text(s.item.name, 48, 24, 34, WHITE, 900);
        if (s.items.empty() && !s.loading) gfx::text(T("Nic tu jeszcze nie ma"), 48, 100, 24, MUTED);
    } else if (s.item.type == "Series") {
        drawRows(s);
        cover(s, 174);
        gfx::text(s.item.name, 48, 24, 40, WHITE, 900);
        gfx::wrapped(s.item.overview, 48, 84, 18, MUTED, 900, 3);
    } else {
        const Texture* t = poster(s.item.id, 400);
        if (t && t->id) gfx::image(*t, 48, 80, 320, 480);
        gfx::text(s.item.name, 410, 90, 44, WHITE, 820);
        std::string facts = s.item.year ? std::to_string(s.item.year) : "";
        if (s.item.runtime) facts += "   " + std::to_string(s.item.runtime / 600000000) + " min";
        gfx::text(facts, 410, 160, 22, MUTED);
        gfx::wrapped(s.item.overview, 410, 210, 22, WHITE, 800, 7);
        if (s.item.position > 0) {
            button(T("Wznów od {0}", clockTime(s.item.position / 1e7)), 410, 480, 280, s.col == 0, press(0));
            button(T("Od początku"), 710, 480, 240, s.col == 1, press(1));
        } else button(T("Oglądaj"), 410, 480, 240, true, press(0));
    }
    if (s.kind == Kind::Home) {  // także bez połączenia: stąd można się wylogować
        gfx::rect(gfx::W - 104, 18, 56, 52, s.col ? BUTTON : PANEL);
        if (s.col) gfx::frame(gfx::W - 104, 18, 56, 52, 3, WHITE);
        if (gear().id) gfx::image(gear(), gfx::W - 92, 28, 32, 32);
        zones.push_back({gfx::W - 114, 8, 76, 72, openSettings});
    }
    bool canGoBack = touch.used && stack.size() > 1;
    if (canGoBack) button(T("Wstecz"), gfx::W - 218, 18, 170, false, [] { screenKey(Key::B); });
    if (s.loading) gfx::text("…", canGoBack ? gfx::W - 280 : s.kind == Kind::Home ? gfx::W - 160 : gfx::W - 70, 10, 44, ACCENT);
    gfx::gradient(0, gfx::H - 60, gfx::W, 60, Color{11, 18, 23, 0}, Color{11, 18, 23, 255});
    gfx::text(s.kind == Kind::Home ? T("A wybierz   X ustawienia   + wyjście") : T("A wybierz   B wstecz   + wyjście"), 48, gfx::H - 32, 16, MUTED);
}

void drawNotice() {
    zones.clear();  // okno zasłania wszystko pod spodem
    gfx::rect(0, 0, gfx::W, gfx::H, Color{0, 0, 0, 170});
    gfx::rect(320, 230, 640, 260, BG);
    gfx::frame(320, 230, 640, 260, 2, ACCENT);
    auto title = [](const std::string& value) { gfx::text(value, (gfx::W - std::min(gfx::textWidth(value, 28), 580)) / 2, 262, 28, WHITE, 580); };
    auto choice = [](int col) {
        return [col] {
            upgrade.col = col;
            noticeKey(Key::A);
        };
    };
    Notice n = upgrade.notice;
    if (n == Notice::Loading) {
        int percent = upgrade.percent;
        title(T("Pobieranie: {0}%", std::to_string(percent)));
        gfx::rect(360, 340, 560, 8, Color{255, 255, 255, 90});
        gfx::rect(360, 340, 5.6f * percent, 8, ACCENT);
    } else if (n == Notice::Offer) {
        title(T("Nowa wersja Kinory: {0}", "0.1." + std::to_string(upgrade.release.build)));
        gfx::wrapped(T("Pobierze się i uruchomi sama. Logowanie i ustawienia zostają."), 360, 320, 20, MUTED, 560, 3);
    } else title(n == Notice::Checking ? "…" : n == Notice::Current ? T("Masz najnowszą wersję") : n == Notice::Restart ? T("Zaktualizowano. Uruchom Kinorę ponownie.")
                 : n == Notice::CheckFailed ? T("Nie udało się sprawdzić aktualizacji") : T("Nie udało się pobrać aktualizacji"));
    if (noticeButtons()) {
        button(n == Notice::Offer ? T("Zaktualizuj") : T("Spróbuj ponownie"), 360, 410, 270, upgrade.col == 0, choice(0));
        button(T("Później"), 650, 410, 270, upgrade.col == 1, choice(1));
    } else button(n == Notice::Loading ? T("Anuluj") : T("Zamknij"), 505, 410, 270, true, choice(0));
}

void drawPlayer() {
    gfx::rect(0, 0, gfx::W, gfx::H, Color{0, 0, 0});
    gfx::yield();
    player.draw();
    gfx::begin();
    if (brightness > 100) gfx::brighten(brightness / 100.0f);
    const Item& item = playback.item;
    std::string title = item.type == "Episode" ? item.seriesName + " · " + item.name : item.name;
    if (playback.failed) {
        std::string error = T("Nie można odtworzyć tego pliku");
        gfx::text(error, (gfx::W - gfx::textWidth(error, 30)) / 2, 320, 30, WHITE);
        if (touch.used) button(T("Wstecz"), 490, 390, 300, true);
        else gfx::text("B", 632, 380, 30, ACCENT);
        zones.push_back({0, 0, gfx::W, gfx::H, stopPlayback});
        return;
    }
    if (!playback.started) gfx::text("…", 620, 330, 56, ACCENT);
    // Dotknięcie filmu pokazuje i chowa sterowanie.
    bool visible = osdVisible();
    zones.push_back({0, 0, gfx::W, gfx::H, [visible] {
        Uint32 now = SDL_GetTicks();
        bool twice = touch.tapAt && now - touch.tapAt < 300;
        touch.tapAt = twice ? 0 : now;
        if (twice) player.togglePause();
        playback.osdUntil = visible && !twice ? 0 : now + 5000;
    }});
    auto hint = [](const std::string& value) {
        gfx::rect(460, 90, 360, 64, Color{0, 0, 0, 170});
        gfx::text(value, (gfx::W - gfx::textWidth(value, 28)) / 2, 104, 28, WHITE);
    };
    if (touch.fast) hint("2×");
    if (touch.dial) {
        bool sound = touch.dial == Touch::Volume;
        int value = sound ? player.boost() : brightness ? brightness : platform::currentBrightness(), most = sound ? 200 : 150;
        hint(sound ? T("Głośność: {0}%", std::to_string(value)) : T("Jasność: {0}", std::to_string(value) + "%"));
        gfx::rect(460, 154, 360, 6, Color{255, 255, 255, 90});
        gfx::rect(460, 154, 360.0f * value / most, 6, ACCENT);
    }
    if (!visible) return;
    if (touch.swiping && touch.scrubbing) {
        int change = static_cast<int>(scrubTo - touch.from);
        std::string where = clockTime(scrubTo), by = (change < 0 ? "-" : "+") + clockTime(std::abs(change));
        gfx::rect(490, 270, 300, 130, Color{0, 0, 0, 170});
        gfx::text(where, (gfx::W - gfx::textWidth(where, 48)) / 2, 284, 48, WHITE);
        gfx::text(by, (gfx::W - gfx::textWidth(by, 24)) / 2, 352, 24, ACCENT);
    }
    if (playback.wantsServer) title += " · " + T("Transkodowanie");
    gfx::gradient(0, gfx::H - 220, gfx::W, 220, Color{0, 0, 0, 0}, Color{0, 0, 0, 230});
    gfx::text(title, 48, gfx::H - 150, 28, WHITE, gfx::W - 96);
    double at = touch.scrubbing ? scrubTo : playback.last, total = filmLength();
    gfx::text(clockTime(at), 48, gfx::H - 102, 18, WHITE);
    gfx::rect(150, gfx::H - 92, 960, 6, Color{255, 255, 255, 90});
    if (total > 0) gfx::rect(150, gfx::H - 92, 960 * std::min(1.0, at / total), 6, ACCENT);
    if (touch.used && total > 0) gfx::rect(142 + 960 * std::min(1.0, at / total), gfx::H - 98, 18, 18, WHITE);
    gfx::text(clockTime(total), 1130, gfx::H - 102, 18, WHITE);
    std::string audio = player.audioName(), subtitle = player.subtitleName();
    audio = T("Dźwięk: {0}", audio.empty() ? "—" : audio);
    subtitle = T("Napisy: {0}", subtitle.empty() ? T("wyłączone") : subtitle);
    std::string volume = T("Głośność: {0}%", std::to_string(player.boost()));
    if (touch.used) {
        // Pusty odstęp między przyciskami nie chowa sterowania.
        zones.push_back({0, gfx::H - 125, gfx::W, 125, [] { playback.osdUntil = SDL_GetTicks() + 5000; }});
        float x = 48;
        auto add = [&x](const std::string& label, float w, Key key) {
            button(label, x, gfx::H - 62, w, false, [key] { playerKey(key); });
            x += w + 8;
        };
        add(T("Wstecz"), 130, Key::B);
        add("-10 s", 90, Key::Left);
        add(player.paused() ? T("Odtwarzaj") : T("Pauza"), 150, Key::A);
        add("+10 s", 90, Key::Right);
        add(audio, 250, Key::Y);
        add(subtitle, 230, Key::X);
        button(volume, x, gfx::H - 62, 200, false, [] { boost(player.boost() >= 200 ? 100 : player.boost() < 100 ? 100 : (player.boost() / 25 + 1) * 25); });
        return;
    }
    std::string tracks = audio + "     " + subtitle + "     " + volume;
    gfx::text(tracks, 48, gfx::H - 70, 18, MUTED, gfx::W - 96);
    gfx::text(T("A pauza   ←→ 10 s   ↑↓ głośność   L/R 60 s   Y dźwięk   X napisy   B wstecz"), 48, gfx::H - 36, 16, MUTED);
}
}  // namespace

int main(int argc, char** argv) {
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
    updater.reset(new Worker());
    load();
    upgrade.file = platform::self(argc, argv);
    address = api.server;
    if (api.token.empty()) showLogin();
    else showHome();
    checkUpdate(false);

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
        if (key == Key::None) return;
        touch.used = false;
        if (wake()) return;
        if (key == Key::Plus) running = false;
        else if (noticeVisible()) noticeKey(key);
        else if (playback.active) playerKey(key);
        else {
            screenKey(key);
            if (key == Key::Up || key == Key::Down || key == Key::Left || key == Key::Right) follow(*stack.back());
        }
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
            if (event.type == SDL_FINGERDOWN) fingerDown(event.tfinger);
            if (event.type == SDL_FINGERMOTION) fingerMotion(event.tfinger);
            if (event.type == SDL_FINGERUP) fingerUp(event.tfinger);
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
        updater->deliver();
        updatePlayback();
        updateQuick();
        updateTouch();
        updateHold();
        if (saveAt && SDL_GetTicks() > saveAt) save();
        // Buforowanie i wczytywanie to też odtwarzanie; pauza i błąd już nie.
        updateSaver(!quick.code.empty() || upgrade.notice == Notice::Loading || (playback.active && !playback.failed && !(playback.started && player.paused())));

        gfx::begin();
        zones.clear();
        if (saver.visible) drawSaver();
        else if (playback.active) drawPlayer();
        else {
            draw();
            if (noticeVisible()) drawNotice();
        }

#ifndef __SWITCH__
        if (getenv("KINORA_SCRIPT") && SDL_GetTicks() > nextStep && worker->idle() && artist->idle() && updater->idle()) {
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
                else if (step.rfind("tap:", 0) == 0 || step.rfind("swipe:", 0) == 0 || step.rfind("drag:", 0) == 0 || step.rfind("double:", 0) == 0 || step.rfind("hold:", 0) == 0 || step == "release") {
                    // Palec: prawdziwe zdarzenia SDL, jak na konsoli. tap:x:y albo swipe:x1:y1:x2:y2
                    float x1 = 0, y1 = 0, x2 = 0, y2 = 0;
                    bool moves = step[0] == 's' || step.rfind("drag", 0) == 0;
                    if (step != "release") sscanf(step.c_str() + step.find(':'), ":%f:%f:%f:%f", &x1, &y1, &x2, &y2);
                    if (!moves) x2 = x1, y2 = y1;
                    auto send = [](Uint32 type, float x, float y) {
                        SDL_Event e;
                        SDL_zero(e);
                        e.type = type;
                        e.tfinger.fingerId = 7;
                        e.tfinger.x = x / gfx::W;
                        e.tfinger.y = y / gfx::H;
                        SDL_PushEvent(&e);
                    };
                    if (step != "release") send(SDL_FINGERDOWN, x1, y1);
                    if (step.rfind("double", 0) == 0) {
                        send(SDL_FINGERUP, x1, y1);
                        send(SDL_FINGERDOWN, x1, y1);
                    }
                    for (int i = 1; i <= 10 && moves; ++i) send(SDL_FINGERMOTION, x1 + (x2 - x1) * i / 10, y1 + (y2 - y1) * i / 10);
                    if (step.rfind("drag", 0) != 0 && step.rfind("hold", 0) != 0) send(SDL_FINGERUP, x2, y2);  // drag i hold: palec zostaje na ekranie

                }
                else if (step.rfind("expect:", 0) == 0) {
                    std::string what = step.substr(7);
                    const Screen& s = *stack.back();
                    bool aside = std::any_of(s.rows.begin(), s.rows.end(), [](const Row& row) { return row.first > 0; });
                    const std::map<std::string, bool> facts = {
                        {"login", s.kind == Kind::Login}, {"settings", !playback.active && s.kind == Kind::Settings}, {"gear", s.kind == Kind::Home && s.col == 1}, {"libraries", s.rows.size() > 2 && s.rows[2].items.size() == 2}, {"home", !playback.active && s.kind == Kind::Home}, {"grid", !playback.active && s.kind == Kind::Grid},
                        {"detail", !playback.active && s.kind == Kind::Detail}, {"player", playback.active && playback.started && !playback.failed},
                        {"top", s.top > 0}, {"start", s.top == 0}, {"aside", aside}, {"late", playback.last > 300}, {"swiped", playback.last > 50 && playback.last < 100}, {"early", playback.last < 45}, {"playing", playback.active && !player.paused()}, {"fast", touch.fast}, {"no-fast", !touch.fast}, {"paused", player.paused()},
                        {"offer", noticeVisible() && upgrade.notice == Notice::Offer}, {"current", upgrade.notice == Notice::Current}, {"update-failed", upgrade.notice == Notice::Failed}, {"no-notice", !noticeVisible()},
                        {"osd", osdVisible()}, {"no-osd", !osdVisible()}};
                    if (!facts.count(what) || !facts.at(what)) {
                        SDL_Log("Kinora: nie tak, jak oczekiwano (%s)", step.c_str());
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
    if (saveAt) save();
    worker.reset();
    artist.reset();
    upgrade.cancel = true;
    updater.reset();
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
