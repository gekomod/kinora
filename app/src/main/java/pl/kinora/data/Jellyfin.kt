package pl.kinora.data

import java.io.File
import java.io.IOException
import java.security.cert.CertificateException
import java.util.concurrent.TimeUnit
import javax.net.ssl.SSLException
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.addJsonObject
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import kotlinx.serialization.json.putJsonArray
import kotlinx.serialization.json.putJsonObject
import okhttp3.HttpUrl
import okhttp3.HttpUrl.Companion.toHttpUrlOrNull
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody

class HttpError(val code: Int) : IOException("HTTP $code")

data class Device(val name: String, val id: String, val version: String)

/** "dom.local:8096/jellyfin/" -> "http://dom.local:8096/jellyfin"; null, gdy to nie jest adres. */
fun normalizeServer(input: String): String? {
    val text = input.trim()
    if (text.isEmpty()) return null
    val withScheme = if ("://" in text) text else "http://$text"
    return withScheme.toHttpUrlOrNull()?.toString()?.trimEnd('/')
}

private fun isLocal(host: String): Boolean =
    '.' !in host || host.endsWith(".local") || host.endsWith(".lan") || host.endsWith(".home") ||
        Regex("""^(10\.|127\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.|100\.(6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.).*""").matches(host)

/** Adresy do sprawdzenia, gdy użytkownik nie podał http:// ani https://. */
fun serverCandidates(input: String): List<String> {
    val text = input.trim().trimEnd('/')
    val normalized = normalizeServer(text) ?: return emptyList()
    if ("://" in text) return listOf(normalized)
    val host = normalized.toHttpUrlOrNull()!!.host
    val hasPort = Regex(""":\d+$""").containsMatchIn(text.substringBefore('/'))
    val order = if (isLocal(host)) listOf("http", "https") else listOf("https", "http")
    val plain = order.map { "$it://$text" }
    // W sieci lokalnej bez portu próbujemy też domyślnych portów Jellyfin i Kinora-Server.
    val ports = if (!hasPort && isLocal(host) && '/' !in text) listOf("http://$text:8096", "http://$text:8787", "https://$text:8920") else emptyList()
    return (ports + plain).mapNotNull(::normalizeServer).distinct()
}

/** Serwer odpowiada, ale urządzenie nie ufa jego certyfikatowi. */
class BadCertificate(cause: Throwable) : IOException(cause)

/** Pierwszy adres, pod którym odpowiada serwer, albo null. */
suspend fun findServer(input: String, device: Device): String? {
    var certificate: Exception? = null
    for (address in serverCandidates(input)) {
        try {
            Jellyfin(address, device).info()
            return address
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            // Próbujemy następny.
            if (e is SSLException && generateSequence<Throwable>(e) { it.cause }.any { it is CertificateException }) certificate = e
        }
    }
    certificate?.let { throw BadCertificate(it) }
    return null
}

/** Ścieżka, której wcześniej nie było. Numery ścieżek mogą się przesunąć, więc ich nie porównujemy. */
fun newSubtitle(before: List<MediaStream>, after: List<MediaStream>): MediaStream? {
    val known = before.map { it.copy(index = 0) }.toMutableList()
    return after.firstOrNull { !known.remove(it.copy(index = 0)) }
}

class Jellyfin(
    val server: String,
    private val device: Device,
    val token: String? = null,
    val userId: String = "",
    private val http: OkHttpClient = defaultClient,
) {
    private val json = Json { ignoreUnknownKeys = true; coerceInputValues = true }

    private fun url(path: String, vararg query: Pair<String, Any?>): HttpUrl {
        val builder = "$server/$path".toHttpUrlOrNull()?.newBuilder() ?: throw IOException("Bad address")
        query.forEach { (k, v) -> if (v != null) builder.addQueryParameter(k, v.toString()) }
        return builder.build()
    }

    fun authorization(): String {
        // Nagłówki HTTP przyjmują tylko ASCII.
        fun clean(s: String) = s.filter { it.code in 32..126 && it != '"' && it != ',' }
        val base = "MediaBrowser Client=\"Kinora\", Device=\"${clean(device.name)}\", " +
            "DeviceId=\"${clean(device.id)}\", Version=\"${clean(device.version)}\""
        return if (token == null) base else "$base, Token=\"$token\""
    }

    /** Sam token, bez przecinków: mpv traktuje przecinek jako separator nagłówków. */
    fun playerAuthorization(): String = "MediaBrowser Token=\"${token.orEmpty()}\""

    private suspend fun call(url: HttpUrl, body: JsonObject? = null, delete: Boolean = false): String = withContext(Dispatchers.IO) {
        val request = Request.Builder().url(url).header("Authorization", authorization())
        if (body != null) request.post(body.toString().toRequestBody("application/json".toMediaType()))
        if (delete) request.delete()
        http.newCall(request.build()).execute().use { response ->
            if (!response.isSuccessful) throw HttpError(response.code)
            response.body?.string().orEmpty()
        }
    }

    private suspend inline fun <reified T> get(url: HttpUrl): T = json.decodeFromString(call(url))

    suspend fun login(username: String, password: String): Profile {
        val body = buildJsonObject { put("Username", username); put("Pw", password) }
        val result: AuthResult = json.decodeFromString(call(url("Users/AuthenticateByName"), body))
        return Profile(server, result.user.id, result.user.name, result.accessToken, result.user.imageTag)
    }

    suspend fun info(): ServerInfo = get(url("System/Info/Public"))

    suspend fun quickConnectStart(): QuickConnect = json.decodeFromString(call(url("QuickConnect/Initiate"), JsonObject(emptyMap())))

    /** Zwraca profil, gdy kod został zatwierdzony na innym urządzeniu. */
    suspend fun quickConnectPoll(secret: String): Profile? {
        if (!get<QuickConnect>(url("QuickConnect/Connect", "secret" to secret)).authenticated) return null
        val body = buildJsonObject { put("Secret", secret) }
        val result: AuthResult = json.decodeFromString(call(url("Users/AuthenticateWithQuickConnect"), body))
        return Profile(server, result.user.id, result.user.name, result.accessToken, result.user.imageTag)
    }

    suspend fun suggestions(): List<Item> = get<ItemList>(
        url("Items/Suggestions", "userId" to userId, "type" to "Movie,Series", "limit" to 20, "fields" to DATES),
    ).items

    /** Pozycje na baner: losowe filmy i seriale, które mają tło. */
    suspend fun featured(): List<Item> = get<ItemList>(
        url(
            "Items", "userId" to userId, "recursive" to true, "includeItemTypes" to "Movie,Series",
            "sortBy" to "Random", "imageTypes" to "Backdrop", "fields" to "Overview,Genres,RemoteTrailers,OriginalTitle", "limit" to 6,
        ),
    ).items

    /** Losowe tła na wygaszacz. */
    suspend fun backdrops(): List<Item> = get<ItemList>(
        url(
            "Items", "userId" to userId, "recursive" to true, "includeItemTypes" to "Movie,Series",
            "sortBy" to "Random", "imageTypes" to "Backdrop", "limit" to 30,
        ),
    ).items

    suspend fun favorites(): List<Item> = get<ItemList>(
        url("Items", "userId" to userId, "recursive" to true, "filters" to "IsFavorite", "includeItemTypes" to "Movie,Series,Episode"),
    ).items

    suspend fun setFavorite(itemId: String, favorite: Boolean) {
        val target = url("UserFavoriteItems/$itemId", "userId" to userId)
        if (favorite) call(target, JsonObject(emptyMap())) else call(target, delete = true)
    }

    /** Odcinek, od którego należy kontynuować serial. */
    suspend fun nextEpisode(seriesId: String): Item? = get<ItemList>(
        url("Shows/NextUp", "userId" to userId, "seriesId" to seriesId, "enableResumable" to true, "limit" to 1),
    ).items.firstOrNull()

    suspend fun setPlayed(itemId: String, played: Boolean) {
        val target = url("UserPlayedItems/$itemId", "userId" to userId)
        if (played) call(target, JsonObject(emptyMap())) else call(target, delete = true)
    }

    suspend fun similar(itemId: String): List<Item> =
        get<ItemList>(url("Items/$itemId/Similar", "userId" to userId, "limit" to 12)).items

    suspend fun publicUsers(): List<User> = get(url("Users/Public"))

    suspend fun views(): List<Item> = get<ItemList>(url("UserViews", "userId" to userId)).items

    suspend fun resume(): List<Item> =
        get<ItemList>(url("UserItems/Resume", "userId" to userId, "mediaTypes" to "Video", "limit" to 20)).items

    suspend fun nextUp(): List<Item> = get<ItemList>(url("Shows/NextUp", "userId" to userId, "limit" to 20)).items

    suspend fun latest(parentId: String? = null): List<Item> =
        get(url("Items/Latest", "userId" to userId, "parentId" to parentId, "limit" to 20, "fields" to DATES))

    /**
     * Przeglądanie biblioteki. Bez [parentId] to wszystkie filmy i seriale.
     * W bibliotekach filmów i seriali szukamy też w podfolderach.
     */
    suspend fun browse(
        parentId: String?,
        collectionType: String?,
        start: Int = 0,
        limit: Int = 60,
        sort: Sort = Sort.NAME,
        filter: Filter = Filter.ALL,
        search: String = "",
    ): ItemList {
        val type = when {
            collectionType == "movies" -> "Movie"
            collectionType == "tvshows" -> "Series"
            parentId == null -> "Movie,Series"
            // W folderach i kolekcjach pokazujemy zawartość; przy szukaniu schodzimy głębiej.
            search.isNotBlank() -> "Movie,Series,Video"
            else -> null
        }
        return get(
            url(
                "Items", "userId" to userId, "parentId" to parentId, "sortBy" to sort.by, "sortOrder" to sort.order,
                "recursive" to type?.let { true }, "includeItemTypes" to type, "filters" to filter.api,
                "searchTerm" to search.trim().ifEmpty { null }, "startIndex" to start, "limit" to limit, "fields" to DATES,
            ),
        )
    }

    suspend fun search(term: String): List<Item> = get<ItemList>(
        url(
            "Items", "userId" to userId, "searchTerm" to term, "recursive" to true,
            "includeItemTypes" to "Movie,Series,Episode", "limit" to 60,
        ),
    ).items

    /** Czołówka odcinka; null także wtedy, gdy serwer nie ma tej funkcji. */
    suspend fun intro(itemId: String): Intro? = try {
        get<SegmentList>(url("MediaSegments/$itemId", "includeSegmentTypes" to "Intro"))
            .items.firstOrNull { it.type == "Intro" && it.endTicks > it.startTicks }
            ?.let { Intro(it.startTicks.toDouble() / TICKS_PER_SECOND, it.endTicks.toDouble() / TICKS_PER_SECOND) }
    } catch (e: CancellationException) {
        throw e
    } catch (e: Exception) {
        null
    }

    /** Prośby o tytuły są tylko w Kinora-Server; inny serwer daje pustą listę. Bez [term]: własne prośby. */
    suspend fun asks(term: String): List<Ask> = try {
        get<AskList>(if (term.isBlank()) url("Kinora/Requests") else url("Kinora/Requests/Search", "searchTerm" to term.trim()))
            .items.distinctBy { it.key }
    } catch (e: CancellationException) {
        throw e
    } catch (e: Exception) {
        if (e is HttpError && e.code == 401) throw e
        emptyList()
    }

    suspend fun ask(ask: Ask) {
        call(url("Kinora/Requests"), buildJsonObject { put("TmdbId", ask.tmdbId); put("Series", ask.series) })
    }

    suspend fun withdraw(id: Long) {
        call(url("Kinora/Requests/$id"), delete = true)
    }

    /** Wymaga nagłówka Authorization. */
    fun askPoster(ask: Ask): String? = ask.poster?.let { url("Kinora/Posters/$it").toString() }

    suspend fun item(id: String): Item = get(url("Items/$id", "userId" to userId))

    suspend fun seasons(seriesId: String): List<Item> =
        get<ItemList>(url("Shows/$seriesId/Seasons", "userId" to userId)).items

    suspend fun episodes(seriesId: String, seasonId: String): List<Item> = get<ItemList>(
        url("Shows/$seriesId/Episodes", "userId" to userId, "seasonId" to seasonId, "fields" to "Overview,MediaSources"),
    ).items

    /** Zawsze oryginalny plik: static=true wyłącza jakiekolwiek przetwarzanie po stronie serwera. */
    fun streamUrl(itemId: String, mediaSourceId: String): String =
        url("Videos/$itemId/stream", "static" to true, "mediaSourceId" to mediaSourceId).toString()

    class Transcode(val url: String, val session: String)

    /** Film przerobiony przez serwer: H.264 nie szerszy niż [width]. Null, gdy serwer odmówił. */
    suspend fun transcode(itemId: String, mediaSourceId: String, width: Int, audioIndex: Int?): Transcode? {
        val rate = if (width > 1280) 20_000_000 else 8_000_000
        val body = buildJsonObject {
            put("UserId", userId)
            put("MediaSourceId", mediaSourceId)
            if (audioIndex != null) put("AudioStreamIndex", audioIndex)
            put("MaxStreamingBitrate", rate)
            put("EnableDirectPlay", false)
            put("EnableDirectStream", false)
            put("EnableTranscoding", true)
            put("AllowVideoStreamCopy", false)
            put("AllowAudioStreamCopy", true)
            putJsonObject("DeviceProfile") {
                put("MaxStreamingBitrate", rate)
                putJsonArray("TranscodingProfiles") {
                    addJsonObject {
                        put("Type", "Video")
                        put("Container", "ts")
                        put("Protocol", "hls")
                        put("Context", "Streaming")
                        put("VideoCodec", "h264")
                        put("AudioCodec", "aac,ac3")
                        put("MaxAudioChannels", "6")
                        putJsonArray("Conditions") {
                            addJsonObject {
                                put("Condition", "LessThanEqual")
                                put("Property", "Width")
                                put("Value", "$width")
                            }
                        }
                    }
                }
            }
        }
        val answer: PlaybackInfo = json.decodeFromString(call(url("Items/$itemId/PlaybackInfo", "userId" to userId), body))
        val path = answer.sources.firstOrNull()?.transcodingUrl ?: return null
        return Transcode(server + path, answer.session.orEmpty())
    }

    suspend fun stopTranscode(session: String) {
        call(url("Videos/ActiveEncodings", "deviceId" to device.id, "playSessionId" to session), delete = true)
    }

    /** Pobiera napisy do pliku. Wyjęcie ich z dużego filmu może serwerowi zająć dłuższą chwilę. */
    suspend fun subtitleFile(itemId: String, mediaSourceId: String, stream: MediaStream, dir: File): File = withContext(Dispatchers.IO) {
        val address = subtitleUrl(itemId, mediaSourceId, stream)
        val request = Request.Builder().url(address).header("Authorization", authorization()).build()
        http.newBuilder().readTimeout(3, TimeUnit.MINUTES).build().newCall(request).execute().use { response ->
            if (!response.isSuccessful) throw HttpError(response.code)
            dir.mkdirs()
            File(dir, "napisy-${stream.index}.${address.substringAfterLast('.')}").apply { writeBytes(response.body!!.bytes()) }
        }
    }

    /** Napisy trzymane obok pliku trzeba dołączyć osobno. */
    fun subtitleUrl(itemId: String, mediaSourceId: String, stream: MediaStream): String {
        val ext = when (stream.codec?.lowercase()) {
            "ass", "ssa" -> "ass"
            "vtt", "webvtt" -> "vtt"
            else -> "srt"
        }
        return url("Videos/$itemId/$mediaSourceId/Subtitles/${stream.index}/Stream.$ext").toString()
    }

    /** Szuka napisów przez wtyczkę serwera; [language] to "pl", "en" albo "de". Najpierw pasujące do pliku, potem popularne. */
    suspend fun findSubtitles(itemId: String, language: String): List<RemoteSubtitle> {
        val code = SUBTITLE_CODES[language] ?: "eng"
        return get<List<RemoteSubtitle>>(url("Items/$itemId/RemoteSearch/Subtitles/$code"))
            .sortedWith(compareByDescending<RemoteSubtitle> { it.matchesFile == true }.thenByDescending { it.downloads ?: 0 })
    }

    /**
     * Serwer pobiera napisy i zapisuje je przy filmie. Plik widać dopiero po odświeżeniu w tle, a o nieudanym
     * pobraniu serwer nie mówi, więc czekamy na nową ścieżkę; null, gdy się nie pojawiła.
     */
    suspend fun addSubtitle(itemId: String, mediaSourceId: String, subtitleId: String, tries: Int = 20, pause: Long = 1_500): MediaStream? {
        suspend fun external() = item(itemId).mediaSources.let { all -> all.firstOrNull { it.id == mediaSourceId } ?: all.firstOrNull() }
            ?.streams.orEmpty().filter { it.type == "Subtitle" && it.isExternal }
        val before = external()
        val target = url("Items/$itemId/RemoteSearch/Subtitles").newBuilder().addPathSegment(subtitleId).build()
        call(target, JsonObject(emptyMap()))
        repeat(tries) {
            newSubtitle(before, external())?.let { return it }
            delay(pause)
        }
        return null
    }

    fun imageUrl(itemId: String, kind: String, width: Int): String =
        url("Items/$itemId/Images/$kind", "fillWidth" to width.takeIf { kind != "Logo" }, "maxWidth" to width).toString()

    fun poster(item: Item): String? = when {
        "Primary" in item.imageTags -> imageUrl(item.id, "Primary", 400)
        item.seriesId != null -> imageUrl(item.seriesId, "Primary", 400)
        else -> null
    }

    fun backdrop(item: Item): String? = when {
        item.backdropTags.isNotEmpty() -> imageUrl(item.id, "Backdrop", 1280)
        item.parentBackdropItemId != null -> imageUrl(item.parentBackdropItemId, "Backdrop", 1280)
        else -> null
    }

    fun logo(item: Item): String? = when {
        "Logo" in item.imageTags -> imageUrl(item.id, "Logo", 600)
        item.parentLogoItemId != null -> imageUrl(item.parentLogoItemId, "Logo", 600)
        else -> null
    }

    fun avatar(user: String, tag: String?): String? =
        tag?.let { url("UserImage", "userId" to user, "tag" to it).toString() }

    enum class Report(val path: String) { START("Sessions/Playing"), PROGRESS("Sessions/Playing/Progress"), STOP("Sessions/Playing/Stopped") }

    suspend fun report(kind: Report, itemId: String, mediaSourceId: String, positionTicks: Long, paused: Boolean, session: String? = null) {
        val body = buildJsonObject {
            put("ItemId", itemId)
            put("MediaSourceId", mediaSourceId)
            put("PositionTicks", positionTicks)
            put("IsPaused", paused)
            put("PlayMethod", if (session == null) "DirectPlay" else "Transcode")
            if (session != null) put("PlaySessionId", session)
            put("CanSeek", true)
        }
        call(url(kind.path), body)
    }

    companion object {
        private val SUBTITLE_CODES = mapOf("pl" to "pol", "en" to "eng", "de" to "ger")
        private const val DATES = "DateCreated,DateLastMediaAdded"

        val defaultClient = OkHttpClient.Builder()
            .connectTimeout(10, TimeUnit.SECONDS)
            .readTimeout(30, TimeUnit.SECONDS)
            .build()
    }
}
