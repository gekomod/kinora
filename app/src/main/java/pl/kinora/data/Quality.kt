package pl.kinora.data

import android.os.Build

/*
 * Sony Bravia z Androidem 7: każda klatka jest kopiowana z dekodera do pamięci, więc duży obraz klatkuje.
 * Mniejszy przygotowuje serwer. Szerokość null oznacza oryginalny plik.
 */
object OldBravia {
    /** Tylko te telewizory proszą serwer o lżejszy film; reszta zawsze gra oryginał. Testy włączają to na emulatorze. */
    var here = Build.VERSION.SDK_INT < 26 && Build.MANUFACTURER.equals("Sony", ignoreCase = true)
}

private const val FULL_HD = 1920
private const val HD = 1280

/** [quality]: "" (automatycznie), "original", "1080" albo "720"; [known]: szerokość, którą telewizor już musiał obniżyć, albo 0. */
fun startWidth(quality: String, known: Int, video: MediaStream?): Int? {
    val limit = when (quality) {
        "original" -> return null
        "1080" -> FULL_HD
        "720" -> HD
        else -> if (known > 0) known else FULL_HD
    }
    return limit.takeIf { (video?.width ?: 0) > it }
}

/** Następny lżejszy wariant albo null, gdy lżejszego nie ma. */
fun lowerWidth(current: Int?, video: MediaStream?): Int? {
    val width = video?.width ?: return null
    return when {
        // Inny format niż H.264 telewizor mógł dekodować bez pomocy sprzętu.
        current == null && (width > FULL_HD || video.codec != "h264") -> FULL_HD
        minOf(current ?: width, width) > HD -> HD
        else -> null
    }
}

/** Wykrywa klatkowanie: co sekundę dostaje licznik zgubionych klatek. Przewijanie, pauza i buforowanie zaczynają pomiar od nowa. */
class StutterMeter {
    private var seconds = -GRACE
    private var before = 0L

    fun tick(drops: Long, steady: Boolean): Boolean {
        if (!steady) { seconds = -GRACE; return false }
        seconds++
        if (seconds <= 0) { before = drops; return false }
        if (seconds < WINDOW) return false
        val lost = drops - before
        seconds = 0
        before = drops
        return lost >= LIMIT
    }

    private companion object {
        const val GRACE = 4
        const val WINDOW = 10
        /** Około 8% klatek filmu. */
        const val LIMIT = 20
    }
}

/** Napisy do włączenia od razu, gdy serwer przerabia film i nie ma ich w strumieniu. [setting] jak w [Settings.subtitles]. */
fun firstSubtitle(streams: List<MediaStream>, setting: String): MediaStream? = when (setting) {
    "no" -> null
    "" -> streams.firstOrNull { it.isDefault }
    else -> streams.firstOrNull { it.language in LANGUAGES[setting].orEmpty() }
}

/** Ścieżka dźwięku w wybranym języku albo null: domyślna z pliku. */
fun firstAudio(streams: List<MediaStream>, setting: String, appLanguage: String): Int? =
    streams.firstOrNull { it.type == "Audio" && it.language in LANGUAGES[setting.ifEmpty { appLanguage }].orEmpty() }?.index
