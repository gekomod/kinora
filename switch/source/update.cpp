#include "update.h"
#include <curl/curl.h>
#include <nlohmann/json.hpp>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <sys/stat.h>
#include "jellyfin.h"

using nlohmann::json;

#ifndef KINORA_BUILD
#define KINORA_BUILD 0
#endif

namespace {
const char* LATEST = "https://api.github.com/repos/gekomod/kinora/releases/latest";
const char* TRUSTED = "https://github.com/gekomod/kinora/releases/download/";

const char* testSource() {
#ifdef __SWITCH__
    return nullptr;
#else
    return getenv("KINORA_UPDATE");
#endif
}

class Sha256 {
public:
    void add(const unsigned char* data, size_t size) {
        length += size;
        while (size--) {
            block[used++] = *data++;
            if (used == 64) flush();
        }
    }
    std::string hex() {
        unsigned long long bits = length * 8;
        const unsigned char one = 0x80, zero = 0;
        add(&one, 1);
        while (used != 56) add(&zero, 1);
        unsigned char tail[8];
        for (int i = 0; i < 8; ++i) tail[i] = static_cast<unsigned char>(bits >> (56 - 8 * i));
        add(tail, 8);
        char out[65];
        for (int i = 0; i < 8; ++i) snprintf(out + i * 8, 9, "%08x", h[i]);
        return out;
    }

private:
    static unsigned turn(unsigned x, int n) { return x >> n | x << (32 - n); }
    void flush() {
        static const unsigned k[64] = {
            0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5, 0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74,
            0x80deb1fe, 0x9bdc06a7, 0xc19bf174, 0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da, 0x983e5152, 0xa831c66d,
            0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967, 0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e,
            0x92722c85, 0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070, 0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5,
            0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3, 0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2};
        unsigned w[64], s[8];
        for (int i = 0; i < 16; ++i) w[i] = unsigned(block[i * 4]) << 24 | unsigned(block[i * 4 + 1]) << 16 | unsigned(block[i * 4 + 2]) << 8 | block[i * 4 + 3];
        for (int i = 16; i < 64; ++i)
            w[i] = w[i - 16] + (turn(w[i - 15], 7) ^ turn(w[i - 15], 18) ^ w[i - 15] >> 3) + w[i - 7] + (turn(w[i - 2], 17) ^ turn(w[i - 2], 19) ^ w[i - 2] >> 10);
        memcpy(s, h, sizeof(s));
        for (int i = 0; i < 64; ++i) {
            unsigned a = s[7] + (turn(s[4], 6) ^ turn(s[4], 11) ^ turn(s[4], 25)) + ((s[4] & s[5]) ^ (~s[4] & s[6])) + k[i] + w[i];
            unsigned b = (turn(s[0], 2) ^ turn(s[0], 13) ^ turn(s[0], 22)) + ((s[0] & s[1]) ^ (s[0] & s[2]) ^ (s[1] & s[2]));
            memmove(s + 1, s, 7 * sizeof(unsigned));
            s[4] += a;
            s[0] = a + b;
        }
        for (int i = 0; i < 8; ++i) h[i] += s[i];
        used = 0;
    }
    unsigned h[8] = {0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a, 0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19};
    unsigned char block[64];
    size_t used = 0;
    unsigned long long length = 0;
};

struct Transfer {
    std::string* text = nullptr;
    FILE* file = nullptr;
    Sha256 sum;
    std::atomic<int>* percent = nullptr;
    const std::atomic<bool>* cancel = nullptr;
};

size_t receive(char* data, size_t size, size_t count, void* out) {
    Transfer& t = *static_cast<Transfer*>(out);
    size_t bytes = size * count;
    if (t.text) {
        t.text->append(data, bytes);
        return bytes;
    }
    t.sum.add(reinterpret_cast<unsigned char*>(data), bytes);
    return fwrite(data, 1, bytes, t.file);
}

int progress(void* out, curl_off_t total, curl_off_t done, curl_off_t, curl_off_t) {
    Transfer& t = *static_cast<Transfer*>(out);
    if (t.percent && total > 0) *t.percent = static_cast<int>(done * 100 / total);
    return t.cancel && *t.cancel;
}

// Osobno od zapytań do serwera filmów, żeby jego token nie trafił do GitHuba.
void get(const std::string& url, Transfer& transfer) {
    CURL* curl = curl_easy_init();
    if (!curl) throw HttpError{0};
    curl_easy_setopt(curl, CURLOPT_URL, url.c_str());
    curl_easy_setopt(curl, CURLOPT_USERAGENT, "Kinora-Switch");
    curl_easy_setopt(curl, CURLOPT_FOLLOWLOCATION, 1L);
    curl_easy_setopt(curl, CURLOPT_FAILONERROR, 1L);
    curl_easy_setopt(curl, CURLOPT_NOSIGNAL, 1L);
    curl_easy_setopt(curl, CURLOPT_CONNECTTIMEOUT, 10L);
    curl_easy_setopt(curl, CURLOPT_LOW_SPEED_LIMIT, 1000L);
    curl_easy_setopt(curl, CURLOPT_LOW_SPEED_TIME, 20L);
    curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, receive);
    curl_easy_setopt(curl, CURLOPT_WRITEDATA, &transfer);
    curl_easy_setopt(curl, CURLOPT_NOPROGRESS, 0L);
    curl_easy_setopt(curl, CURLOPT_XFERINFOFUNCTION, progress);
    curl_easy_setopt(curl, CURLOPT_XFERINFODATA, &transfer);
    CURLcode result = curl_easy_perform(curl);
    long status = 0;
    curl_easy_getinfo(curl, CURLINFO_RESPONSE_CODE, &status);
    curl_easy_cleanup(curl);
    if (result != CURLE_OK) throw HttpError{status};
}

bool exists(const std::string& file) {
    struct stat info;
    return stat(file.c_str(), &info) == 0;
}
}  // namespace

int update::build() { return testSource() ? 1 : KINORA_BUILD; }
bool update::available() {
#ifdef __SWITCH__
    return build() > 0;
#else
    return testSource();
#endif
}

update::Release update::check() {
    std::string body;
    Transfer transfer;
    transfer.text = &body;
    get(testSource() ? testSource() : LATEST, transfer);
    json answer = json::parse(body, nullptr, false);
    int number = 0;
    if (!answer.is_object() || !answer.contains("tag_name") || !answer["tag_name"].is_string() ||
        sscanf(answer["tag_name"].get<std::string>().c_str(), "v0.1.%d", &number) != 1) throw HttpError{500};
    if (number <= build() || !answer.contains("assets") || !answer["assets"].is_array()) return {};
    auto field = [](const json& j, const char* key) {
        auto it = j.find(key);
        return it != j.end() && it->is_string() ? it->get<std::string>() : std::string();
    };
    for (const json& asset : answer["assets"]) {
        if (!asset.is_object() || field(asset, "name") != "Kinora.nro") continue;
        std::string url = field(asset, "browser_download_url"), sum = field(asset, "digest");
        if (sum.rfind("sha256:", 0) != 0 || (!testSource() && url.rfind(TRUSTED, 0) != 0)) return {};
        return {number, url, sum.substr(7)};
    }
    return {};  // plik dla Switcha trafia do wydania chwilę po pozostałych
}

bool update::install(const Release& release, const std::string& file, std::atomic<int>& percent, const std::atomic<bool>& cancel) {
    if (file.empty()) return false;
    const std::string fresh = file + ".new", old = file + ".old";
    Transfer transfer;
    transfer.percent = &percent;
    transfer.cancel = &cancel;
    transfer.file = fopen(fresh.c_str(), "wb");
    if (!transfer.file) return false;
    bool good = true;
    try {
        get(release.url, transfer);
    } catch (const HttpError&) {
        good = false;
    }
    if (fclose(transfer.file) != 0) good = false;
    if (!good || cancel || transfer.sum.hex() != release.sha256) {
        remove(fresh.c_str());
        return false;
    }
    // Karta SD nie pozwala nadpisać pliku zmianą nazwy, więc stary na chwilę odsuwamy.
    remove(old.c_str());
    if (exists(file) && rename(file.c_str(), old.c_str()) != 0) {
        remove(fresh.c_str());
        return false;
    }
    if (rename(fresh.c_str(), file.c_str()) != 0) {
        rename(old.c_str(), file.c_str());
        remove(fresh.c_str());
        return false;
    }
    remove(old.c_str());
    return true;
}
