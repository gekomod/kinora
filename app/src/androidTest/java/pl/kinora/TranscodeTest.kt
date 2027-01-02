package pl.kinora

import android.os.Build
import android.util.Log
import android.view.KeyEvent
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.createAndroidComposeRule
import androidx.lifecycle.ViewModelProvider
import androidx.test.platform.app.InstrumentationRegistry
import kotlinx.coroutines.runBlocking
import okhttp3.OkHttpClient
import okhttp3.Request
import org.junit.After
import org.junit.Assume.assumeTrue
import org.junit.Rule
import org.junit.Test
import pl.kinora.data.Device
import pl.kinora.data.Jellyfin
import pl.kinora.data.OldBravia
import pl.kinora.data.Settings
import pl.kinora.data.Updates
import pl.kinora.ui.AppState
import pl.kinora.ui.AppUpdate
import pl.kinora.ui.Screen

private const val SERVER = "http://10.0.2.2:8096"

/** Android 7 udaje starą Sony Bravia: film 1080p przychodzi z serwera jako 720p, z napisami z pliku. */
class TranscodeTest {
    init { Updates.source = "" }

    @get:Rule val app = createAndroidComposeRule<MainActivity>()

    private val instrumentation = InstrumentationRegistry.getInstrumentation()

    @After fun restore() {
        OldBravia.here = false
        Settings(instrumentation.targetContext).quality = ""
    }

    private fun shot(name: String) {
        Thread.sleep(1_000)
        instrumentation.uiAutomation.executeShellCommand("mkdir -p /sdcard/Download/kinora").close()
        instrumentation.uiAutomation.executeShellCommand("screencap -p /sdcard/Download/kinora/$name.png").close()
        Thread.sleep(1_000)
    }

    private fun await(name: String, found: () -> Boolean) {
        Log.i("TVFOCUS", "czekam: $name")
        val end = System.currentTimeMillis() + 60_000
        while (!found()) {
            if (System.currentTimeMillis() >= end) { shot("99-blad"); error("Nie doczekaliśmy się: $name") }
            app.mainClock.advanceTimeBy(200)
            Thread.sleep(200)
        }
    }

    @Test fun smallerFilmFromServer() {
        assumeTrue(Build.VERSION.SDK_INT < 26)
        OldBravia.here = true
        Settings(instrumentation.targetContext).apply { quality = "720"; subtitles = "pl" }
        val device = Device("test", "kinora-transcode-test", "1")
        val profile = runBlocking { Jellyfin(SERVER, device).login("test", "test1234") }
        val api = Jellyfin(SERVER, device, profile.token, profile.userId)
        val film = runBlocking { api.search("Borsuk").first() }
        app.mainClock.autoAdvance = false
        app.runOnUiThread {
            val state = ViewModelProvider(app.activity)[AppState::class.java]
            AppUpdate.later(app.activity)
            state.profile = profile
            state.nav.reset(Screen.Home, Screen.Player(film.id, true))
        }
        await("odtwarzacz") { app.onAllNodes(hasTestTag("seek")).fetchSemanticsNodes().isNotEmpty() }
        // Długość filmu znana jest dopiero po wczytaniu strumienia.
        await("film wczytany") {
            // Pasek chowa się po 5 s, a serwer może potrzebować więcej.
            if (app.onAllNodes(hasTestTag("seek")).fetchSemanticsNodes().isEmpty()) instrumentation.sendKeyDownUpSync(KeyEvent.KEYCODE_DPAD_UP)
            listOf("1:59", "2:00", "2:01").any { app.onAllNodes(hasText(it)).fetchSemanticsNodes().isNotEmpty() }
        }
        await("serwer przerabia film") {
            val request = Request.Builder().url("$SERVER/Sessions").header("Authorization", api.authorization()).build()
            OkHttpClient().newCall(request).execute().use { it.body!!.string() }.contains("\"PlayMethod\":\"Transcode\"")
        }
        repeat(25) { app.mainClock.advanceTimeBy(200); Thread.sleep(200) }
        shot("95-lzejszy-film")
        Settings(instrumentation.targetContext).subtitles = ""
    }
}
