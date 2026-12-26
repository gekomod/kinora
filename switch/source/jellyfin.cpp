#include "jellyfin.h"
#include <curl/curl.h>
#include <nlohmann/json.hpp>
#include <cstdlib>

using nlohmann::json;

namespace {
size_t collect(char* data, size_t size, size_t count, void* out) {
    static_cast<std::string*>(out)->append(data, size * count);
    return size * count;
}

std::string escape(const std::string& value) {
    char* coded = curl_easy_escape(nullptr, value.c_str(), static_cast<int>(value.size()));
    std::string out = coded ? coded : "";
    curl_free(coded);
    return out;
}

// Jellyfin potrafi przysłać null zamiast pominąć pole.
std::string text(const json& j, const char* key) {
    auto it = j.find(key);
    return it != j.end() && it->is_string() ? it->get<std::string>() : "";
}
long long number(const json& j, const char* key) {
    auto it = j.find(key);
    return it != j.end() && it->is_number() ? it->get<long long>() : 0;
}
bool has(const json& j, const char* key) {
    auto it = j.find(key);
    return it != j.end() && !it->is_null();
}

Item parse(const json& j) {
    Item i;
    i.id = text(j, "Id");
    i.name = text(j, "Name");
    i.type = text(j, "Type");
    i.overview = text(j, "Overview");
    i.seriesId = text(j, "SeriesId");
    i.seriesName = text(j, "SeriesName");
    i.seasonId = text(j, "SeasonId");
    i.collectionType = text(j, "CollectionType");
    i.year = static_cast<int>(number(j, "ProductionYear"));
    i.season = static_cast<int>(number(j, "ParentIndexNumber"));
    i.episode = static_cast<int>(number(j, "IndexNumber"));
    i.runtime = number(j, "RunTimeTicks");
    if (has(j, "UserData")) i.position = number(j["UserData"], "PlaybackPositionTicks");
    if (has(j, "ImageTags")) i.imageTag = text(j["ImageTags"], "Primary");
    i.thumbId = i.id;
    if (i.imageTag.empty() && !i.seriesId.empty()) i.thumbId = i.seriesId;
    if (has(j, "MediaSources") && !j["MediaSources"].empty()) {
        const json& source = j["MediaSources"][0];
        i.sourceId = text(source, "Id");
        if (has(source, "MediaStreams")) {
            for (const json& s : source["MediaStreams"]) {
                Stream st;
                st.type = text(s, "Type");
                st.codec = text(s, "Codec");
                st.language = text(s, "Language");
                st.title = text(s, "DisplayTitle");
                st.index = static_cast<int>(number(s, "Index"));
                st.width = static_cast<int>(number(s, "Width"));
                st.height = static_cast<int>(number(s, "Height"));
                if (number(s, "BitDepth")) st.bitDepth = static_cast<int>(number(s, "BitDepth"));
                st.external = has(s, "IsExternal") && s["IsExternal"].get<bool>();
                i.streams.push_back(st);
            }
        }
    }
    return i;
}

std::vector<Item> parseList(const std::string& body) {
    json j = json::parse(body, nullptr, false);
    std::vector<Item> out;
    if (j.is_discarded()) throw HttpError{500};
    const json& list = j.is_array() ? j : j["Items"];
    for (const json& entry : list) out.push_back(parse(entry));
    return out;
}
}  // namespace

bool needsTranscode(const Item& item) {
    for (const Stream& s : item.streams) {
        if (s.type != "Video") continue;
        if (s.width > 1920 || s.height > 1088) return true;
        if (s.codec != "h264" && s.height > 720) return true;
        if (s.codec == "h264" && s.bitDepth > 8) return true;
        return false;
    }
    return false;
}

std::vector<std::string> serverCandidates(std::string input) {
    while (!input.empty() && (input.back() == ' ' || input.back() == '/')) input.pop_back();
    while (!input.empty() && input.front() == ' ') input.erase(0, 1);
    if (input.empty()) return {};
    if (input.rfind("http://", 0) == 0 || input.rfind("https://", 0) == 0) return {input};
    std::vector<std::string> out = {"https://" + input, "http://" + input};
    if (input.find(':') == std::string::npos) out.push_back("http://" + input + ":8096");
    return out;
}

std::string Jellyfin::fetch(const std::string& method, const std::string& url, const std::string& body, std::string* effective) const {
    CURL* curl = curl_easy_init();
    if (!curl) throw HttpError{0};
    std::string out;
    std::string auth = "Authorization: MediaBrowser Client=\"Kinora\", Device=\"Nintendo Switch\", DeviceId=\"" + deviceId +
                       "\", Version=\"0.1\"" + (token.empty() ? "" : ", Token=\"" + token + "\"");
    curl_slist* headers = curl_slist_append(nullptr, auth.c_str());
    if (!body.empty()) headers = curl_slist_append(headers, "Content-Type: application/json");
    curl_easy_setopt(curl, CURLOPT_URL, url.c_str());
    curl_easy_setopt(curl, CURLOPT_CUSTOMREQUEST, method.c_str());
    curl_easy_setopt(curl, CURLOPT_HTTPHEADER, headers);
    if (!body.empty()) curl_easy_setopt(curl, CURLOPT_POSTFIELDS, body.c_str());
    curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, collect);
    curl_easy_setopt(curl, CURLOPT_WRITEDATA, &out);
    curl_easy_setopt(curl, CURLOPT_CONNECTTIMEOUT, 8L);
    curl_easy_setopt(curl, CURLOPT_TIMEOUT, 20L);
    curl_easy_setopt(curl, CURLOPT_FOLLOWLOCATION, 1L);
    curl_easy_setopt(curl, CURLOPT_NOSIGNAL, 1L);
#ifndef __SWITCH__
    if (const char* ca = getenv("KINORA_CA")) curl_easy_setopt(curl, CURLOPT_CAINFO, ca);
#endif
    CURLcode result = curl_easy_perform(curl);
    if (effective) {
        char* last = nullptr;
        curl_easy_getinfo(curl, CURLINFO_EFFECTIVE_URL, &last);
        if (last) *effective = last;
    }
    long status = 0;
    curl_easy_getinfo(curl, CURLINFO_RESPONSE_CODE, &status);
    curl_slist_free_all(headers);
    curl_easy_cleanup(curl);
    if (result != CURLE_OK) {
        throw HttpError{0};
    }
    if (status >= 400) throw HttpError{status};
    return out;
}

std::string Jellyfin::findServer(const std::string& address) const {
    for (const std::string& candidate : serverCandidates(address)) {
        std::string found = candidate;
        try {
            const std::string probe = "/System/Info/Public";
            std::string last;
            json info = json::parse(fetch("GET", candidate + probe, "", &last), nullptr, false);
            if (info.is_discarded() || !has(info, "Id")) continue;
            // Serwer mógł przekierować (zwykle na https): dalej rozmawiamy z celem.
            if (last.size() > probe.size() && last.compare(last.size() - probe.size(), probe.size(), probe) == 0)
                found = last.substr(0, last.size() - probe.size());
        } catch (const HttpError&) {
            continue;
        }
        return found;
    }
    throw HttpError{0};
}

void Jellyfin::accept(const std::string& body) {
    json answer = json::parse(body, nullptr, false);
    if (answer.is_discarded() || !has(answer, "User")) throw HttpError{500};
    token = text(answer, "AccessToken");
    userId = text(answer["User"], "Id");
}

void Jellyfin::login(const std::string& address, const std::string& user, const std::string& password) {
    token.clear();
    server = findServer(address);
    json body = {{"Username", user}, {"Pw", password}};
    accept(fetch("POST", server + "/Users/AuthenticateByName", body.dump()));
}

std::string Jellyfin::quickStart(const std::string& address, std::string* secret) {
    token.clear();
    server = findServer(address);
    json answer = json::parse(fetch("POST", server + "/QuickConnect/Initiate", "{}"), nullptr, false);
    if (answer.is_discarded() || !answer.is_object() || text(answer, "Code").empty()) throw HttpError{500};
    *secret = text(answer, "Secret");
    return text(answer, "Code");
}

bool Jellyfin::quickPoll(const std::string& secret) {
    json answer = json::parse(fetch("GET", server + "/QuickConnect/Connect?secret=" + escape(secret)), nullptr, false);
    if (answer.is_discarded() || !answer.is_object() || !answer.value("Authenticated", false)) return false;
    json body = {{"Secret", secret}};
    accept(fetch("POST", server + "/Users/AuthenticateWithQuickConnect", body.dump()));
    return true;
}

std::vector<Item> Jellyfin::views() {
    std::vector<Item> out;
    for (const Item& i : parseList(fetch("GET", server + "/UserViews?userId=" + userId))) {
        const std::string& c = i.collectionType;
        if (c.empty() || c == "movies" || c == "tvshows" || c == "boxsets" || c == "homevideos" || c == "mixed") {
            out.push_back(i);
            out.back().type = "CollectionFolder";
        }
    }
    return out;
}
std::vector<Item> Jellyfin::resume() { return parseList(fetch("GET", server + "/UserItems/Resume?mediaTypes=Video&limit=20&userId=" + userId)); }
std::vector<Item> Jellyfin::nextUp() { return parseList(fetch("GET", server + "/Shows/NextUp?limit=20&userId=" + userId)); }
std::vector<Item> Jellyfin::latest(const std::string& parentId) {
    return parseList(fetch("GET", server + "/Items/Latest?limit=20&userId=" + userId + "&parentId=" + parentId));
}
std::vector<Item> Jellyfin::backdrops() {
    return parseList(fetch("GET", server + "/Items?recursive=true&includeItemTypes=Movie%2CSeries&sortBy=Random&imageTypes=Backdrop&limit=30&userId=" + userId));
}
std::vector<Item> Jellyfin::children(const Item& library, int start, int limit, int* total) {
    std::string types = library.collectionType == "tvshows" ? "Series" : library.collectionType == "movies" ? "Movie" : "Movie,Series";
    std::string body = fetch("GET", server + "/Items?recursive=true&sortBy=SortName&userId=" + userId + "&parentId=" + library.id +
                                        "&includeItemTypes=" + escape(types) + "&startIndex=" + std::to_string(start) +
                                        "&limit=" + std::to_string(limit));
    json j = json::parse(body, nullptr, false);
    if (total) *total = j.is_discarded() ? 0 : static_cast<int>(number(j, "TotalRecordCount"));
    return parseList(body);
}
std::vector<Item> Jellyfin::seasons(const std::string& seriesId) {
    return parseList(fetch("GET", server + "/Shows/" + seriesId + "/Seasons?userId=" + userId));
}
std::vector<Item> Jellyfin::episodes(const std::string& seriesId, const std::string& seasonId) {
    return parseList(fetch("GET", server + "/Shows/" + seriesId + "/Episodes?fields=Overview&userId=" + userId + "&seasonId=" + seasonId));
}
Item Jellyfin::item(const std::string& id) {
    json j = json::parse(fetch("GET", server + "/Items/" + id + "?userId=" + userId), nullptr, false);
    if (j.is_discarded()) throw HttpError{500};
    return parse(j);
}

std::string Jellyfin::transcode(const Item& item, std::string* session) {
    json profile = {{"Type", "Video"},        {"Container", "ts"},   {"Protocol", "hls"},
                    {"Context", "Streaming"}, {"VideoCodec", "h264"}, {"AudioCodec", "aac"},
                    {"MaxAudioChannels", "2"}};
    profile["Conditions"] = json::array({{{"Condition", "LessThanEqual"}, {"Property", "Width"}, {"Value", "1280"}}});
    json body = {{"UserId", userId},
                 {"MediaSourceId", item.sourceId},
                 {"MaxStreamingBitrate", 8000000},
                 {"EnableDirectPlay", false},
                 {"EnableDirectStream", false},
                 {"EnableTranscoding", true},
                 {"AllowVideoStreamCopy", false},
                 {"DeviceProfile", {{"MaxStreamingBitrate", 8000000}, {"TranscodingProfiles", json::array({profile})}}}};
    json answer = json::parse(fetch("POST", server + "/Items/" + item.id + "/PlaybackInfo?userId=" + userId, body.dump()), nullptr, false);
    if (answer.is_discarded() || !has(answer, "MediaSources") || answer["MediaSources"].empty()) throw HttpError{500};
    std::string url = text(answer["MediaSources"][0], "TranscodingUrl");
    if (url.empty()) throw HttpError{403};
    if (session) *session = text(answer, "PlaySessionId");
    return server + url;
}
void Jellyfin::stopTranscode(const std::string& session) {
    fetch("DELETE", server + "/Videos/ActiveEncodings?deviceId=" + escape(deviceId) + "&playSessionId=" + escape(session));
}
void Jellyfin::report(const char* kind, const Item& item, double seconds, bool paused, const std::string& session) {
    std::string k = kind;
    std::string path = k == "start" ? "/Sessions/Playing" : k == "stop" ? "/Sessions/Playing/Stopped" : "/Sessions/Playing/Progress";
    json body = {{"ItemId", item.id}, {"MediaSourceId", item.sourceId}, {"PositionTicks", static_cast<long long>(seconds * 1e7)},
                 {"IsPaused", paused}, {"CanSeek", true}, {"PlayMethod", session.empty() ? "DirectPlay" : "Transcode"}};
    if (!session.empty()) body["PlaySessionId"] = session;
    fetch("POST", server + path, body.dump());
}

std::string Jellyfin::streamUrl(const Item& item) const {
    return server + "/Videos/" + item.id + "/stream?static=true&mediaSourceId=" + item.sourceId + "&ApiKey=" + token;
}
std::string Jellyfin::subtitleUrl(const Item& item, int index) const {
    return server + "/Videos/" + item.id + "/" + item.sourceId + "/Subtitles/" + std::to_string(index) + "/Stream.srt?ApiKey=" + token;
}
std::string Jellyfin::imageUrl(const std::string& id, const char* kind, int width) const {
    return server + "/Items/" + id + "/Images/" + kind + "?maxWidth=" + std::to_string(width);
}
