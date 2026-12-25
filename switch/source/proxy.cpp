#include "proxy.h"
#include <arpa/inet.h>
#include <curl/curl.h>
#include <netinet/in.h>
#include <poll.h>
#include <sys/socket.h>
#include <unistd.h>
#include <atomic>
#include <cstdlib>
#include <list>
#include <memory>
#include <thread>

#ifndef MSG_NOSIGNAL
#define MSG_NOSIGNAL 0
#endif

namespace {
struct Client {
    int socket = -1;
    std::atomic<bool> done{false};
    std::string headers;  // nagłówki odpowiedzi serwera do przekazania
    bool sent = false;
    std::thread thread;
};

std::string base;
int listener = -1;
std::atomic<bool> stopping{false};
std::thread acceptor;

bool sendAll(int socket, const char* data, size_t size) {
    while (size > 0 && !stopping) {
        pollfd waiting{socket, POLLOUT, 0};
        // Wstrzymany odtwarzacz nie czyta; czekamy, ale dajemy się zatrzymać.
        if (poll(&waiting, 1, 200) == 0) continue;
        ssize_t n = send(socket, data, size, MSG_NOSIGNAL);
        if (n <= 0) return false;
        data += n;
        size -= static_cast<size_t>(n);
    }
    return size == 0;
}

size_t header(char* data, size_t size, size_t count, void* user) {
    Client* client = static_cast<Client*>(user);
    std::string line(data, size * count);
    if (line.rfind("HTTP/", 0) == 0) {
        // Nowa odpowiedź (np. po przekierowaniu) zastępuje poprzednią.
        auto space = line.find(' ');
        client->headers = "HTTP/1.1 " + line.substr(space + 1);
    } else {
        std::string lower = line;
        for (char& c : lower) c = static_cast<char>(tolower(static_cast<unsigned char>(c)));
        for (const char* wanted : {"content-type:", "content-length:", "content-range:", "accept-ranges:"})
            if (lower.rfind(wanted, 0) == 0) client->headers += line;
    }
    return size * count;
}

bool sendHeaders(Client* client) {
    if (client->sent) return true;
    client->sent = true;
    std::string out = client->headers + "Connection: close\r\n\r\n";
    return sendAll(client->socket, out.data(), out.size());
}

size_t body(char* data, size_t size, size_t count, void* user) {
    Client* client = static_cast<Client*>(user);
    if (!sendHeaders(client) || !sendAll(client->socket, data, size * count)) return 0;
    return size * count;
}

int progress(void* user, curl_off_t, curl_off_t, curl_off_t, curl_off_t) {
    Client* client = static_cast<Client*>(user);
    if (stopping) return 1;
    // Odtwarzacz zamknął połączenie (np. przy przewijaniu): przerywamy pobieranie.
    pollfd gone{client->socket, POLLIN, 0};
    char byte;
    if (poll(&gone, 1, 0) > 0 && recv(client->socket, &byte, 1, MSG_PEEK) <= 0) return 1;
    return 0;
}

void serve(Client* client) {
    std::string request;
    char buffer[2048];
    while (!stopping && request.find("\r\n\r\n") == std::string::npos && request.size() < 16384) {
        pollfd waiting{client->socket, POLLIN, 0};
        if (poll(&waiting, 1, 200) == 0) continue;
        ssize_t n = recv(client->socket, buffer, sizeof(buffer), 0);
        if (n <= 0) break;
        request.append(buffer, static_cast<size_t>(n));
    }
    auto from = request.find(' '), to = request.find(' ', from + 1);
    CURL* curl = from != std::string::npos && to != std::string::npos ? curl_easy_init() : nullptr;
    if (curl) {
        std::string url = base + request.substr(from + 1, to - from - 1);
        curl_slist* headers = nullptr;
        auto range = request.find("\r\nRange:");
        if (range != std::string::npos) headers = curl_slist_append(headers, request.substr(range + 2, request.find("\r\n", range + 2) - range - 2).c_str());
        curl_easy_setopt(curl, CURLOPT_URL, url.c_str());
        curl_easy_setopt(curl, CURLOPT_HTTPHEADER, headers);
        curl_easy_setopt(curl, CURLOPT_HEADERFUNCTION, header);
        curl_easy_setopt(curl, CURLOPT_HEADERDATA, client);
        curl_easy_setopt(curl, CURLOPT_WRITEFUNCTION, body);
        curl_easy_setopt(curl, CURLOPT_WRITEDATA, client);
        curl_easy_setopt(curl, CURLOPT_XFERINFOFUNCTION, progress);
        curl_easy_setopt(curl, CURLOPT_XFERINFODATA, client);
        curl_easy_setopt(curl, CURLOPT_NOPROGRESS, 0L);
        curl_easy_setopt(curl, CURLOPT_FOLLOWLOCATION, 1L);
        curl_easy_setopt(curl, CURLOPT_CONNECTTIMEOUT, 8L);
        curl_easy_setopt(curl, CURLOPT_NOSIGNAL, 1L);
#ifndef __SWITCH__
        if (const char* ca = getenv("KINORA_CA")) curl_easy_setopt(curl, CURLOPT_CAINFO, ca);
#endif
        CURLcode result = curl_easy_perform(curl);
        if (result == CURLE_OK) sendHeaders(client);  // odpowiedź bez treści
        else if (!client->sent) {
            const std::string error = "HTTP/1.1 502 Bad Gateway\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
            sendAll(client->socket, error.data(), error.size());
        }
        curl_slist_free_all(headers);
        curl_easy_cleanup(curl);
    }
    shutdown(client->socket, SHUT_RDWR);
    client->done = true;
}

void run() {
    std::list<std::unique_ptr<Client>> clients;
    auto reap = [&clients](bool all) {
        for (auto it = clients.begin(); it != clients.end();) {
            if (all || (*it)->done) {
                (*it)->thread.join();
                close((*it)->socket);
                it = clients.erase(it);
            } else ++it;
        }
    };
    while (!stopping) {
        pollfd waiting{listener, POLLIN, 0};
        if (poll(&waiting, 1, 100) > 0) {
            int socket = accept(listener, nullptr, nullptr);
            if (socket >= 0) {
                clients.push_back(std::unique_ptr<Client>(new Client()));
                Client* client = clients.back().get();
                client->socket = socket;
                client->thread = std::thread(serve, client);
            }
        }
        reap(false);
    }
    reap(true);
}
}  // namespace

namespace proxy {
std::string start(const std::string& address) {
    stop();
    base = address;
    listener = socket(AF_INET, SOCK_STREAM, 0);
    if (listener < 0) return "";
    sockaddr_in local{};
    local.sin_family = AF_INET;
    local.sin_addr.s_addr = htonl(INADDR_LOOPBACK);
    socklen_t length = sizeof(local);
    if (bind(listener, reinterpret_cast<sockaddr*>(&local), sizeof(local)) != 0 || listen(listener, 8) != 0 ||
        getsockname(listener, reinterpret_cast<sockaddr*>(&local), &length) != 0) {
        close(listener);
        listener = -1;
        return "";
    }
    stopping = false;
    acceptor = std::thread(run);
    return "http://127.0.0.1:" + std::to_string(ntohs(local.sin_port));
}

void stop() {
    if (listener < 0) return;
    stopping = true;
    acceptor.join();
    close(listener);
    listener = -1;
}
}  // namespace proxy
