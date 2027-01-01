package pl.kinora.player

import android.content.Context
import android.os.Build
import android.os.Handler
import android.os.Looper
import android.util.Base64
import android.view.SurfaceHolder
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import dev.jdtech.mpv.MPVLib
import java.io.File
import java.security.KeyStore
import java.security.cert.X509Certificate
import pl.kinora.R

data class Track(val id: Int, val type: String, val label: String, val selected: Boolean)

/** Cienka otoczka na mpv. Wszystkie pola stanu zmieniają się na wątku głównym. */
class MpvPlayer(
    context: Context,
    private val url: String,
    authorization: String,
    startSeconds: Double,
    private val subtitles: List<Pair<String, String>>,
    preferences: Map<String, String> = emptyMap(),
) : SurfaceHolder.Callback, MPVLib.EventObserver {
    var position by mutableStateOf(startSeconds)
        private set
    var duration by mutableStateOf(0.0)
        private set
    var paused by mutableStateOf(false)
        private set
    var buffering by mutableStateOf(true)
        private set
    var loaded by mutableStateOf(false)
        private set
    var tracks by mutableStateOf(emptyList<Track>())
        private set

    /** Klatki zgubione od początku filmu. */
    val drops: Long get() = lost.values.sum()
    private val lost = mutableMapOf<String, Long>()

    var onFinished: () -> Unit = {}
    var onError: () -> Unit = {}

    private val main = Handler(Looper.getMainLooper())
    private val mpv: MPVLib = checkNotNull(MPVLib.create(context))
    private var alive = true
    private var attached = false
    private var started = false

    init {
        // Telewizory z Androidem 7 mają mało pamięci, a obraz prosto z dekodera wymaga Androida 8.
        val old = Build.VERSION.SDK_INT < 26
        mapOf(
            "profile" to "fast",
            "vo" to "gpu",
            "gpu-context" to "android",
            "opengl-es" to "yes",
            // Najpierw sprzęt, w razie porażki dekodowanie programowe (FFmpeg w aplikacji).
            "hwdec" to if (old) "mediacodec-copy" else "mediacodec,mediacodec-copy",
            "hwdec-codecs" to "h264,hevc,mpeg4,mpeg2video,vp8,vp9,av1",
            "ao" to "audiotrack",
            "tls-verify" to "yes",
            "tls-ca-file" to caFile(context),
            "sub-fonts-dir" to "/system/fonts",
            "sub-font" to "Roboto",
            "http-header-fields" to "Authorization: $authorization",
            "demuxer-max-bytes" to if (old) "32MiB" else "64MiB",
            "demuxer-max-back-bytes" to if (old) "8MiB" else "32MiB",
            "network-timeout" to "30",
            "idle" to "yes",
            "force-window" to "no",
            "start" to startSeconds.toString(),
        ).plus(preferences).forEach { (k, v) -> mpv.setOptionString(k, v) }
        mpv.init()
        // Logi mpv mogłyby zawierać adresy i nagłówki.
        mpv.requestLogMessages("no")
        mpv.addObserver(this)
        mpv.observeProperty("time-pos", MPVLib.MpvFormat.MPV_FORMAT_DOUBLE)
        mpv.observeProperty("duration", MPVLib.MpvFormat.MPV_FORMAT_DOUBLE)
        mpv.observeProperty("pause", MPVLib.MpvFormat.MPV_FORMAT_FLAG)
        mpv.observeProperty("paused-for-cache", MPVLib.MpvFormat.MPV_FORMAT_FLAG)
        mpv.observeProperty("track-list/count", MPVLib.MpvFormat.MPV_FORMAT_INT64)
        DROPS.forEach { mpv.observeProperty(it, MPVLib.MpvFormat.MPV_FORMAT_INT64) }
        mpv.observeProperty("aid", MPVLib.MpvFormat.MPV_FORMAT_STRING)
        mpv.observeProperty("sid", MPVLib.MpvFormat.MPV_FORMAT_STRING)
    }

    /** mpv nie zna magazynu certyfikatów Androida, więc zapisujemy go do pliku PEM. */
    private fun caFile(context: Context): String {
        val file = File(context.cacheDir, "cacert.pem")
        val store = KeyStore.getInstance("AndroidCAStore").apply { load(null) }
        file.bufferedWriter().use { out ->
            // Te same dodatkowe certyfikaty co w res/xml/network.xml.
            out.write(context.resources.openRawResource(R.raw.letsencrypt).bufferedReader().use { it.readText() })
            for (alias in store.aliases()) {
                val cert = store.getCertificate(alias) as? X509Certificate ?: continue
                out.write("-----BEGIN CERTIFICATE-----\n")
                out.write(Base64.encodeToString(cert.encoded, Base64.DEFAULT))
                out.write("-----END CERTIFICATE-----\n")
            }
        }
        return file.absolutePath
    }

    private fun run(block: MPVLib.() -> Unit) {
        if (alive) mpv.block()
    }

    fun togglePause() = run { setPropertyBoolean("pause", !paused) }
    fun pause() = run { setPropertyBoolean("pause", true) }
    fun play() = run { setPropertyBoolean("pause", false) }
    fun seekTo(seconds: Double) = run {
        if (!loaded) return@run
        val target = seconds.coerceIn(0.0, (duration - 1).coerceAtLeast(0.0))
        position = target
        command(arrayOf("seek", target.toString(), "absolute"))
    }
    /** true: obraz wypełnia ekran (z przycięciem), false: cały kadr. */
    fun fill(on: Boolean) = run { setPropertyString("panscan", if (on) "1.0" else "0.0") }
    fun seekBy(seconds: Int) = seekTo(position + seconds)
    fun select(type: String, id: Int?) = run {
        setPropertyString(if (type == "audio") "aid" else "sid", id?.toString() ?: "no")
    }

    /** Dołącza napisy w trakcie filmu i od razu je włącza. */
    fun addSubtitle(url: String, title: String) = run { command(arrayOf("sub-add", url, "select", title)) }

    private fun readTracks(): List<Track> = (0 until (mpv.getPropertyInt("track-list/count") ?: 0)).mapNotNull { i ->
        val type = mpv.getPropertyString("track-list/$i/type") ?: return@mapNotNull null
        val id = mpv.getPropertyInt("track-list/$i/id") ?: return@mapNotNull null
        val label = listOfNotNull(
            mpv.getPropertyString("track-list/$i/lang"),
            mpv.getPropertyString("track-list/$i/title"),
            mpv.getPropertyString("track-list/$i/codec"),
        ).joinToString(" · ").ifEmpty { "#$id" }
        Track(id, type, label, mpv.getPropertyBoolean("track-list/$i/selected") == true)
    }

    private fun refreshTracks() = main.post { if (alive) tracks = readTracks() }

    override fun eventProperty(property: String, value: Double) {
        main.post {
            if (property == "time-pos" && loaded) position = value
            if (property == "duration") duration = value
        }
    }

    override fun eventProperty(property: String, value: Boolean) {
        main.post {
            if (property == "pause") paused = value
            if (property == "paused-for-cache") buffering = value
        }
    }

    override fun eventProperty(property: String, value: Long) {
        if (property in DROPS) main.post { lost[property] = value } else refreshTracks()
    }
    override fun eventProperty(property: String, value: String) { refreshTracks() }

    override fun event(eventId: Int) {
        if (eventId == MPVLib.MpvEvent.MPV_EVENT_FILE_LOADED) main.post {
            loaded = true
            buffering = false
            run { subtitles.forEach { (url, title) -> command(arrayOf("sub-add", url, "auto", title)) } }
            refreshTracks()
        }
    }

    override fun eventEndFile(reason: Int, error: Int) {
        main.post {
            if (!alive) return@post
            when (reason) {
                MPVLib.MpvEndFileReason.MPV_END_FILE_REASON_ERROR -> onError()
                // Zerwane połączenie potrafi wyglądać jak koniec pliku.
                MPVLib.MpvEndFileReason.MPV_END_FILE_REASON_EOF ->
                    if (loaded && (duration <= 0 || position > duration * 0.9)) onFinished() else onError()
            }
        }
    }

    override fun surfaceCreated(holder: SurfaceHolder) = run {
        attachSurface(holder.surface)
        attached = true
        setPropertyString("force-window", "yes")
        setPropertyString("vo", "gpu")
        if (!started) {
            started = true
            command(arrayOf("loadfile", url))
        }
    }

    override fun surfaceChanged(holder: SurfaceHolder, format: Int, width: Int, height: Int) =
        run { setPropertyString("android-surface-size", "${width}x$height") }

    override fun surfaceDestroyed(holder: SurfaceHolder) = detach()

    private fun detach() = run {
        if (!attached) return@run
        setPropertyString("vo", "null")
        setPropertyString("force-window", "no")
        detachSurface()
        attached = false
    }

    fun release() {
        if (!alive) return
        detach()
        alive = false
        mpv.removeObserver(this)
        mpv.destroy()
    }

    private companion object {
        val DROPS = listOf("frame-drop-count", "decoder-frame-drop-count")
    }
}
