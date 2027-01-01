package pl.kinora.data

import android.content.Context

/** Ustawienia odtwarzania, wspólne dla profili na tym urządzeniu. */
class Settings(context: Context) {
    private val prefs = context.getSharedPreferences("settings", Context.MODE_PRIVATE)

    /** Język aplikacji: "" (jak w systemie), "pl", "en" albo "de". */
    var language: String
        get() = prefs.getString("language", "")!!
        set(value) = prefs.edit().putString("language", value).apply()

    /** "" (jak język aplikacji), "pl", "en", "de" albo "file" (jak w pliku). */
    var audio: String
        get() = prefs.getString("audio", "")!!
        set(value) = prefs.edit().putString("audio", value).apply()

    /** "", "pl", "en", "de" albo "no" (wyłączone). */
    var subtitles: String
        get() = prefs.getString("subtitles", "")!!
        set(value) = prefs.edit().putString("subtitles", value).apply()

    /** Tylko [OldBravia]: "" (automatycznie), "original", "1080" albo "720". */
    var quality: String
        get() = prefs.getString("quality", "")!!
        set(value) = prefs.edit().putString("quality", value).remove("autoWidth").apply()

    /** Szerokość obrazu, do której trzeba było zejść, bo film klatkował; 0: nie trzeba było. */
    var autoWidth: Int
        get() = prefs.getInt("autoWidth", 0)
        set(value) = prefs.edit().putInt("autoWidth", value).apply()

    /** Numer wydania, którego użytkownik nie chciał instalować. */
    var skippedUpdate: Int
        get() = prefs.getInt("skippedUpdate", 0)
        set(value) = prefs.edit().putInt("skippedUpdate", value).apply()

    var autoplay: Boolean
        get() = prefs.getBoolean("autoplay", true)
        set(value) = prefs.edit().putBoolean("autoplay", value).apply()

    /** Wygaszacz ekranu po 2 minutach bezczynności. */
    var saver: Boolean
        get() = prefs.getBoolean("saver", true)
        set(value) = prefs.edit().putBoolean("saver", value).apply()

    var fill: Boolean
        get() = prefs.getBoolean("fill", false)
        set(value) = prefs.edit().putBoolean("fill", value).apply()

    /** [appLanguage]: język, w którym działa aplikacja. */
    fun playerOptions(appLanguage: String): Map<String, String> = playerOptions(audio, subtitles, fill, appLanguage)
}

internal val LANGUAGES = mapOf("pl" to listOf("pol", "pl"), "en" to listOf("eng", "en"), "de" to listOf("ger", "deu", "de"))

fun playerOptions(audio: String, subtitles: String, fill: Boolean, appLanguage: String): Map<String, String> = buildMap {
    val codes = LANGUAGES.mapValues { it.value.joinToString(",") }
    codes[audio.ifEmpty { appLanguage }]?.let { put("alang", it) }
    codes[subtitles]?.let { put("slang", it) }
    if (subtitles == "no") put("sid", "no")
    if (fill) put("panscan", "1.0")
}
