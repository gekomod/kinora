package pl.kinora.data

import android.content.Context

/** Ustawienia odtwarzania, wspólne dla profili na tym urządzeniu. */
class Settings(context: Context) {
    private val prefs = context.getSharedPreferences("settings", Context.MODE_PRIVATE)

    /** "", "pl" albo "en". */
    var audio: String
        get() = prefs.getString("audio", "")!!
        set(value) = prefs.edit().putString("audio", value).apply()

    /** "", "pl", "en" albo "no" (wyłączone). */
    var subtitles: String
        get() = prefs.getString("subtitles", "")!!
        set(value) = prefs.edit().putString("subtitles", value).apply()

    var autoplay: Boolean
        get() = prefs.getBoolean("autoplay", true)
        set(value) = prefs.edit().putBoolean("autoplay", value).apply()

    var fill: Boolean
        get() = prefs.getBoolean("fill", false)
        set(value) = prefs.edit().putBoolean("fill", value).apply()

    fun playerOptions(): Map<String, String> = buildMap {
        val codes = mapOf("pl" to "pol,pl", "en" to "eng,en")
        codes[audio]?.let { put("alang", it) }
        codes[subtitles]?.let { put("slang", it) }
        if (subtitles == "no") put("sid", "no")
        if (fill) put("panscan", "1.0")
    }
}
