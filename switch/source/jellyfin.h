// Mały klient Jellyfin (libcurl + JSON), bez zależności od konsoli.
#pragma once
#include <string>
#include <vector>

struct Stream {
    std::string type, codec, language, title;
    int index = 0, width = 0, height = 0, bitDepth = 8;
    bool external = false;
};

struct Item {
    std::string id, name, type, overview, seriesId, seriesName, seasonId, collectionType, imageTag, thumbId, sourceId;
    int year = 0, season = 0, episode = 0;
    long long position = 0, runtime = 0;  // w tikach, 10 000 000 na sekundę
    std::vector<Stream> streams;
};

struct HttpError {
    long status;  // 0 = brak połączenia
};

// Czy konsola nie udźwignie dekodowania tego obrazu i ma go przerobić serwer.
bool needsTranscode(const Item& item);
// Adresy do sprawdzenia dla tego, co wpisał użytkownik (bez http:// też).
std::vector<std::string> serverCandidates(std::string input);

class Jellyfin {
public:
    std::string server, token, userId, deviceId = "switch";

    // Rzucają HttpError.
    void login(const std::string& address, const std::string& user, const std::string& password);
    // Logowanie kodem: zwraca cyfry do pokazania, a w secret klucz do sprawdzania zgody.
    std::string quickStart(const std::string& address, std::string* secret);
    // True: ktoś zatwierdził kod i konsola jest zalogowana.
    bool quickPoll(const std::string& secret);
    std::vector<Item> views();
    std::vector<Item> resume();
    std::vector<Item> nextUp();
    std::vector<Item> latest(const std::string& parentId);
    std::vector<Item> children(const Item& library, int start, int limit, int* total);
    std::vector<Item> seasons(const std::string& seriesId);
    std::vector<Item> episodes(const std::string& seriesId, const std::string& seasonId);
    Item item(const std::string& id);
    std::vector<Item> backdrops();  // losowe tła na wygaszacz
    // Adres strumienia HLS 720p H.264; session dostaje identyfikator do zakończenia.
    std::string transcode(const Item& item, std::string* session);
    void stopTranscode(const std::string& session);
    void report(const char* kind, const Item& item, double seconds, bool paused, const std::string& session);

    std::string streamUrl(const Item& item) const;
    std::string subtitleUrl(const Item& item, int index) const;
    std::string imageUrl(const std::string& id, const char* kind, int width) const;
    // Pobiera dowolny adres; używane też do plakatów.
    std::string fetch(const std::string& method, const std::string& url, const std::string& body = "", std::string* effective = nullptr) const;

private:
    std::string findServer(const std::string& address) const;
    void accept(const std::string& body);
};
