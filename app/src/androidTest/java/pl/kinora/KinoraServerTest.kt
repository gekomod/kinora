package pl.kinora

import android.view.KeyEvent
import androidx.activity.ComponentActivity
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.hasAnyAncestor
import androidx.compose.ui.test.hasAnyDescendant
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isFocused
import androidx.compose.ui.test.junit4.createAndroidComposeRule
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTextReplacement
import androidx.test.platform.app.InstrumentationRegistry
import java.util.Collections
import kotlinx.coroutines.runBlocking
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import okhttp3.mockwebserver.Dispatcher
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.mockwebserver.RecordedRequest
import org.junit.After
import org.junit.Rule
import org.junit.Test
import pl.kinora.data.Device
import pl.kinora.data.Jellyfin
import pl.kinora.player.PlayerScreen
import pl.kinora.ui.DiscoverScreen
import pl.kinora.ui.Navigator
import pl.kinora.ui.Screen

private const val REAL = "http://10.0.2.2:8096"

/** To, co ma tylko Kinora-Server: prośby i czołówki. Udaje je pośrednik, a resztę podaje testowy Jellyfin. */
class KinoraServerTest {
    @get:Rule val app = createAndroidComposeRule<ComponentActivity>()

    private val instrumentation = InstrumentationRegistry.getInstrumentation()
    private val http = OkHttpClient()
    private val sent: MutableList<String> = Collections.synchronizedList(mutableListOf())
    @Volatile private var asked = false
    @Volatile private var full = false

    private val server = MockWebServer().apply {
        dispatcher = object : Dispatcher() {
            override fun dispatch(request: RecordedRequest): MockResponse {
                val path = request.path.orEmpty()
                return when {
                    path.startsWith("/MediaSegments/") -> json("""{"Items":[{"Type":"Intro","StartTicks":0,"EndTicks":2400000000}]}""")
                    path.startsWith("/Kinora/") -> asks(request, path)
                    path.startsWith("/Videos/") -> MockResponse().setResponseCode(302).setHeader("Location", REAL + path)
                    else -> forward(request, path)
                }
            }
        }
    }

    private fun json(text: String) = MockResponse().setHeader("Content-Type", "application/json").setBody(text)

    private fun asks(request: RecordedRequest, path: String): MockResponse {
        val film = """"TmdbId":77,"Series":false,"Title":"Film Marzeń","Year":2024,"Overview":"O spełnianiu próśb.","Poster":null"""
        return when {
            request.method == "POST" -> {
                sent += request.body.readUtf8()
                if (full) MockResponse().setResponseCode(409) else { asked = true; json("{}") }
            }
            request.method == "DELETE" -> { sent += path; asked = false; MockResponse().setResponseCode(204) }
            "/Search" in path -> json("""{"Items":[{$film,"Status":${if (asked) "\"new\"" else "null"}}]}""")
            else -> json(if (asked) """{"Items":[{"Id":5,$film,"Status":"new"}]}""" else """{"Items":[]}""")
        }
    }

    private fun forward(request: RecordedRequest, path: String): MockResponse {
        val body = if (request.method == "POST") request.body.readByteArray().toRequestBody() else null
        val real = Request.Builder().url(REAL + path).method(request.method!!, body)
        listOf("Authorization", "Content-Type").forEach { name -> request.getHeader(name)?.let { real.header(name, it) } }
        return http.newCall(real.build()).execute().use { answer ->
            MockResponse().setResponseCode(answer.code).setHeader("Content-Type", answer.header("Content-Type") ?: "text/plain")
                .setBody(okio.Buffer().write(answer.body?.bytes() ?: ByteArray(0)))
        }
    }

    @After fun stop() = server.shutdown()

    private fun connect(): Jellyfin {
        server.start()
        val address = server.url("/").toString().trimEnd('/')
        val device = Device("test", "kinora-server-test", "1")
        val profile = runBlocking { Jellyfin(address, device).login("test", "test1234") }
        return Jellyfin(address, device, profile.token, profile.userId)
    }

    private fun shot(name: String) {
        Thread.sleep(1_000)
        instrumentation.uiAutomation.executeShellCommand("mkdir -p /sdcard/Download/kinora").close()
        instrumentation.uiAutomation.executeShellCommand("screencap -p /sdcard/Download/kinora/$name.png").close()
        Thread.sleep(1_000)
    }

    /** Zegar testu przesuwamy sami: film i animacje nigdy nie są bezczynne. */
    private fun tick(ms: Long = 300) {
        app.mainClock.advanceTimeBy(ms)
        Thread.sleep(ms)
    }

    private fun key(code: Int) {
        instrumentation.sendKeyDownUpSync(code)
        tick()
    }

    private fun seen(what: SemanticsMatcher) = app.onAllNodes(what).fetchSemanticsNodes().isNotEmpty()

    private fun await(name: String, found: () -> Boolean) {
        val end = System.currentTimeMillis() + 45_000
        while (!found()) {
            if (System.currentTimeMillis() >= end) {
                shot("89-blad")
                error("Nie doczekaliśmy się: $name")
            }
            tick(100)
        }
    }

    private fun focusOn(tag: String) = seen(isFocused() and hasTestTag(tag))

    @Test fun introIsSkippedWithRemote() {
        val api = connect()
        val episode = runBlocking {
            val series = api.browse(null, "tvshows").items.first().id
            api.episodes(series, api.seasons(series).first().id).first().id
        }
        app.mainClock.autoAdvance = false
        app.setContent { MaterialTheme { PlayerScreen(api, episode, true, onExit = {}, onNext = {}) } }
        instrumentation.setInTouchMode(false)
        await("przycisk czołówki") { seen(hasTestTag("skip")) }
        // Pasek jest widoczny: fokus przechodzi z „Play” na „Pomiń czołówkę”.
        await("fokus na przycisku") { focusOn("skip") }
        shot("80-czolowka")
        await("schowany pasek") { !seen(hasTestTag("seek")) }
        check(seen(hasTestTag("skip"))) { "przycisk ma być widoczny także bez paska" }
        shot("81-czolowka-bez-paska")

        key(KeyEvent.KEYCODE_DPAD_CENTER)
        await("koniec czołówki") { !seen(hasTestTag("skip")) }
        check(!seen(hasTestTag("seek"))) { "OK w czołówce nie ma zatrzymywać filmu ani otwierać paska" }
        // Czołówka kończy się w 4:00.
        key(KeyEvent.KEYCODE_DPAD_UP)
        await("film za czołówką") { seen(hasText("4:", substring = true)) }
        check(focusOn("playpause")) { "poza czołówką fokus jest na „Play”" }
        shot("82-po-czolowce")

        // Z powrotem w czołówce: przycisk naciśnięty przy widocznym pasku oddaje fokus.
        app.onNode(hasTestTag("seek")).performSemanticsAction(SemanticsActions.RequestFocus)
        tick()
        repeat(3) { key(KeyEvent.KEYCODE_DPAD_LEFT) }
        await("przycisk po cofnięciu") { seen(hasTestTag("skip")) }
        app.onNode(hasTestTag("skip")).performClick()
        await("koniec czołówki po dotknięciu") { !seen(hasTestTag("skip")) }
    }

    @Test fun titleIsRequestedAndWithdrawn() {
        val api = connect()
        val nav = Navigator(mutableStateListOf(Screen.Home, Screen.Discover))
        app.mainClock.autoAdvance = false
        app.setContent { MaterialTheme { Surface { DiscoverScreen(api, nav) {} } } }
        instrumentation.setInTouchMode(false)
        val dialog = hasTestTag("ask-dialog")
        val inDialog = hasAnyAncestor(dialog)
        fun text(id: Int) = app.activity.getString(id)
        fun label(id: Int) = hasTestTag("ask-m77") and (hasText(text(id)) or hasAnyDescendant(hasText(text(id))))
        fun search(term: String) = app.onNode(hasSetTextAction()).performTextReplacement(term)
        fun openDialog() {
            app.onNode(hasTestTag("ask-m77")).performSemanticsAction(SemanticsActions.RequestFocus)
            tick()
            key(KeyEvent.KEYCODE_DPAD_CENTER)
            await("okno prośby") { seen(dialog) }
            // Przypadkowe OK niczego nie wysyła.
            await("fokus na Anuluj") { seen(isFocused() and inDialog and hasText(text(R.string.cancel))) }
        }
        fun confirm(id: Int) = app.onNode(hasText(text(id)) and hasClickAction() and inDialog).performClick()

        await("ekran szukania") { seen(hasSetTextAction()) }
        search("film")
        await("tytuł spoza biblioteki") { seen(label(R.string.ask_send)) }
        shot("83-prosby")
        openDialog()
        shot("84-prosba-okno")
        key(KeyEvent.KEYCODE_DPAD_CENTER)
        await("zamknięte okno") { !seen(dialog) }
        check(sent.isEmpty()) { "Anuluj wysłało prośbę: $sent" }

        openDialog()
        confirm(R.string.ask_send)
        await("czeka na zgodę") { seen(label(R.string.ask_waiting)) }
        check(sent.single() == """{"TmdbId":77,"Series":false}""") { "wysłano $sent" }

        // Własne prośby przy pustym polu, pod propozycjami.
        search("")
        val mine = hasText(text(R.string.asks_mine))
        await("własne prośby") {
            if (seen(hasTestTag("found"))) runCatching { app.onNode(hasTestTag("found")).performScrollToNode(hasTestTag("ask-m77")) }
            seen(mine) && seen(hasTestTag("ask-m77"))
        }
        shot("85-wlasne-prosby")
        openDialog()
        confirm(R.string.ask_withdraw)
        await("wycofana prośba") { !seen(hasTestTag("ask-m77")) }
        check(sent.last() == "/Kinora/Requests/5") { "wysłano $sent" }
        await("fokus po wycofaniu") { seen(isFocused()) }

        // Odmowa serwera: zrozumiały komunikat.
        full = true
        search("film")
        await("znowu do poproszenia") { seen(label(R.string.ask_send)) }
        openDialog()
        confirm(R.string.ask_send)
        await("odmowa") { seen(hasText(text(R.string.ask_refused))) }
        shot("86-odmowa")
    }
}
