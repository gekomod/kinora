package pl.kinora.data

import java.io.IOException
import java.util.concurrent.TimeUnit
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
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

    private suspend fun call(url: HttpUrl, body: JsonObject? = null): String = withContext(Dispatchers.IO) {
        val request = Request.Builder().url(url).header("Authorization", authorization())
        if (body != null) request.post(body.toString().toRequestBody("application/json".toMediaType()))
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

    suspend fun publicUsers(): List<User> = get(url("Users/Public"))

    suspend fun views(): List<Item> = get<ItemList>(url("UserViews", "userId" to userId)).items

    suspend fun resume(): List<Item> =
        get<ItemList>(url("UserItems/Resume", "userId" to userId, "mediaTypes" to "Video", "limit" to 20)).items

    suspend fun nextUp(): List<Item> = get<ItemList>(url("Shows/NextUp", "userId" to userId, "limit" to 20)).items

    suspend fun latest(parentId: String): List<Item> =
        get(url("Items/Latest", "userId" to userId, "parentId" to parentId, "limit" to 20))

    /** W bibliotekach filmów i seriali szukamy też w podfolderach. */
    suspend fun library(parentId: String, collectionType: String?, start: Int): ItemList {
        val type = when (collectionType) {
            "movies" -> "Movie"
            "tvshows" -> "Series"
            else -> null
        }
        return get(
            url(
                "Items", "userId" to userId, "parentId" to parentId, "sortBy" to "SortName",
                "recursive" to type?.let { true }, "includeItemTypes" to type,
                "startIndex" to start, "limit" to 100,
            ),
        )
    }

    suspend fun search(term: String): List<Item> = get<ItemList>(
        url(
            "Items", "userId" to userId, "searchTerm" to term, "recursive" to true,
            "includeItemTypes" to "Movie,Series,Episode", "limit" to 60,
        ),
    ).items

    suspend fun item(id: String): Item = get(url("Items/$id", "userId" to userId))

    suspend fun seasons(seriesId: String): List<Item> =
        get<ItemList>(url("Shows/$seriesId/Seasons", "userId" to userId)).items

    suspend fun episodes(seriesId: String, seasonId: String): List<Item> = get<ItemList>(
        url("Shows/$seriesId/Episodes", "userId" to userId, "seasonId" to seasonId, "fields" to "Overview"),
    ).items

    /** Zawsze oryginalny plik: static=true wyłącza jakiekolwiek przetwarzanie po stronie serwera. */
    fun streamUrl(itemId: String, mediaSourceId: String): String =
        url("Videos/$itemId/stream", "static" to true, "mediaSourceId" to mediaSourceId).toString()

    /** Napisy trzymane obok pliku trzeba dołączyć osobno. */
    fun subtitleUrl(itemId: String, mediaSourceId: String, stream: MediaStream): String {
        val ext = when (stream.codec?.lowercase()) {
            "ass", "ssa" -> "ass"
            "vtt", "webvtt" -> "vtt"
            else -> "srt"
        }
        return url("Videos/$itemId/$mediaSourceId/Subtitles/${stream.index}/Stream.$ext").toString()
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

    suspend fun report(kind: Report, itemId: String, mediaSourceId: String, positionTicks: Long, paused: Boolean) {
        val body = buildJsonObject {
            put("ItemId", itemId)
            put("MediaSourceId", mediaSourceId)
            put("PositionTicks", positionTicks)
            put("IsPaused", paused)
            put("PlayMethod", "DirectPlay")
            put("CanSeek", true)
        }
        call(url(kind.path), body)
    }

    companion object {
        val defaultClient = OkHttpClient.Builder()
            .connectTimeout(10, TimeUnit.SECONDS)
            .readTimeout(30, TimeUnit.SECONDS)
            .build()
    }
}
