package pl.kinora.data

import java.net.URLEncoder
import java.util.concurrent.ConcurrentHashMap
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import okhttp3.HttpUrl.Companion.toHttpUrlOrNull
import okhttp3.Request

/**
 * Zwiastun z YouTube: najpierw link z metadanych Jellyfin, potem zwykła strona wyszukiwania.
 * To drugie nie jest oficjalnym API i może przestać działać, gdy YouTube zmieni stronę.
 */
object Trailers {
    private val id = Regex("[A-Za-z0-9_-]{11}")
    private val result = Regex(
        """"videoRenderer":\{"videoId":"([A-Za-z0-9_-]{11})".*?"title":\{"runs":\[\{"text":"((?:[^"\\]|\\.)*)"""",
        RegexOption.DOT_MATCHES_ALL,
    )
    private val cache = ConcurrentHashMap<String, String>()

    fun videoId(url: String): String? {
        val parsed = url.toHttpUrlOrNull() ?: return null
        val candidate = when (parsed.host.removePrefix("www.").removePrefix("m.")) {
            "youtu.be" -> parsed.pathSegments.firstOrNull()
            "youtube.com" -> parsed.queryParameter("v")
            else -> null
        }
        return candidate?.takeIf(id::matches)
    }

    private fun words(text: String) = text.lowercase().split(Regex("[^\\p{L}\\p{N}]+")).filter { it.isNotEmpty() }

    /** Pierwszy wynik, który ma w nazwie cały tytuł i słowo „zwiastun” lub „trailer”. */
    fun pick(page: String, titles: List<String>): String? {
        val wanted = titles.map(::words).filter { it.isNotEmpty() }
        return result.findAll(page).firstOrNull { match ->
            val found = words(match.groupValues[2].replace("\\u0026", " ")).toSet()
            ("zwiastun" in found || "trailer" in found) && wanted.any { title -> found.containsAll(title) }
        }?.groupValues?.get(1)
    }

    suspend fun find(item: Item, language: String): String? {
        item.remoteTrailers.firstNotNullOfOrNull { videoId(it.url) }?.let { return it }
        if (item.type != "Movie" && item.type != "Series") return null
        cache[item.id]?.let { return it }
        val word = if (language == "pl") "zwiastun" else "trailer"
        val query = URLEncoder.encode("${item.name} ${item.year ?: ""} $word", "UTF-8")
        return try {
            withContext(Dispatchers.IO) {
                val request = Request.Builder()
                    .url("https://www.youtube.com/results?search_query=$query")
                    .header("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/130 Safari/537.36")
                    .header("Accept-Language", language)
                    // Odrzucenie opcjonalnych ciasteczek, inaczej w UE pojawia się strona zgody.
                    .header("Cookie", "SOCS=CAI")
                    .build()
                Jellyfin.defaultClient.newCall(request).execute().use { response ->
                    if (!response.isSuccessful) null
                    else pick(response.body?.string().orEmpty(), listOfNotNull(item.name, item.originalTitle))
                }
            }?.also { cache[item.id] = it }
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            null
        }
    }
}
