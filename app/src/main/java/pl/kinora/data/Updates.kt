package pl.kinora.data

import java.io.File
import java.io.IOException
import java.security.MessageDigest
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.withContext
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import okhttp3.OkHttpClient
import okhttp3.Request

data class Update(val build: Int, val version: String, val url: String, val sha256: String)

/** Nowe wersje z wydań na GitHubie. */
object Updates {
    private const val LATEST = "https://api.github.com/repos/gekomod/kinora/releases/latest"
    private const val TRUSTED = "https://github.com/gekomod/kinora/releases/download/"

    /** Testy podają własny adres; pusty wyłącza sprawdzanie. */
    var source = LATEST

    // Osobne zapytania, bez nagłówków i tokenu serwera filmów.
    private fun get(url: String, http: OkHttpClient) =
        http.newCall(Request.Builder().url(url).header("User-Agent", "Kinora-Android").build()).execute().also {
            if (!it.isSuccessful) { it.close(); throw HttpError(it.code) }
        }

    /** Pliki pasujące do urządzenia, od najlepszego. Zwykłe wymagają Androida 8. */
    fun files(sdk: Int, abis: List<String>): List<String> =
        if (sdk < 26) abis.filter { it == "armeabi-v7a" }.map { "kinora-$it-android7.apk" }
        else abis.map { "kinora-$it.apk" } + "kinora-universal.apk"

    /** Nowsze wydanie z plikiem dla tego urządzenia albo null. */
    suspend fun check(current: Int, names: List<String>, http: OkHttpClient = Jellyfin.defaultClient): Update? = withContext(Dispatchers.IO) {
        // Wersja zbudowana lokalnie ma numer 1 i inny podpis.
        if (source.isEmpty() || current <= 1) return@withContext null
        try {
            val release = Json.parseToJsonElement(get(source, http).use { it.body!!.string() }).jsonObject
            val tag = release.getValue("tag_name").jsonPrimitive.content
            val build = Regex("""v0\.1\.(\d+)""").matchEntire(tag)?.groupValues?.get(1)?.toInt() ?: throw IOException("Nieznana wersja $tag")
            if (build <= current) return@withContext null
            val files = release.getValue("assets").jsonArray.map { it.jsonObject }.associateBy { it.getValue("name").jsonPrimitive.content }
            val file = names.firstNotNullOfOrNull(files::get) ?: return@withContext null
            val url = file.getValue("browser_download_url").jsonPrimitive.content
            val digest = file["digest"]?.jsonPrimitive?.content.orEmpty()
            if (!digest.startsWith("sha256:") || (source == LATEST && !url.startsWith(TRUSTED))) return@withContext null
            Update(build, tag.drop(1), url, digest.removePrefix("sha256:"))
        } catch (e: IllegalArgumentException) {
            throw IOException(e)
        } catch (e: NoSuchElementException) {
            throw IOException(e)
        }
    }

    /** Zwraca sprawdzony plik; już pobrany bierze ponownie. */
    suspend fun download(update: Update, dir: File, http: OkHttpClient = Jellyfin.defaultClient, progress: (Float) -> Unit = {}): File =
        withContext(Dispatchers.IO) {
            val file = File(dir, "kinora-${update.build}.apk")
            if (file.exists() && sum(file) == update.sha256) return@withContext file
            dir.deleteRecursively()
            if (!dir.mkdirs()) throw IOException("Brak miejsca na plik")
            val part = File(dir, "pobieranie")
            try {
                get(update.url, http).use { response ->
                    val body = response.body!!
                    val total = body.contentLength()
                    part.outputStream().use { out ->
                        body.byteStream().use { input ->
                            val buffer = ByteArray(256 * 1024)
                            var done = 0L
                            while (true) {
                                ensureActive()
                                val n = input.read(buffer)
                                if (n < 0) break
                                out.write(buffer, 0, n)
                                done += n
                                if (total > 0) progress(done.toFloat() / total)
                            }
                        }
                    }
                }
                if (sum(part) != update.sha256) throw IOException("Zła suma kontrolna")
                if (!part.renameTo(file)) throw IOException("Nie można zapisać pliku")
                file
            } finally {
                part.delete()
            }
        }

    private fun sum(file: File): String {
        val digest = MessageDigest.getInstance("SHA-256")
        file.inputStream().use { input ->
            val buffer = ByteArray(256 * 1024)
            while (true) {
                val n = input.read(buffer)
                if (n < 0) break
                digest.update(buffer, 0, n)
            }
        }
        return digest.digest().joinToString("") { "%02x".format(it) }
    }
}
