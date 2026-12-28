package pl.kinora

import android.util.Log
import android.view.KeyEvent
import android.view.WindowManager.LayoutParams.FLAG_SECURE
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsNode
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.isFocused
import androidx.compose.ui.test.junit4.createAndroidComposeRule
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performImeAction
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTextInput
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.test.platform.app.InstrumentationRegistry
import org.junit.Rule
import org.junit.Test
import pl.kinora.data.Updates

/** Android TV: po zalogowaniu wszystko klawiszami pilota. Wynikiem są zrzuty i log fokusu. */
class TvTest {
    init { Updates.source = "" }  // okno z nową wersją zasłoniłoby ekrany

    @get:Rule val app = createAndroidComposeRule<MainActivity>()

    private val instrumentation = InstrumentationRegistry.getInstrumentation()
    private var step = 0

    private fun shell(command: String) = instrumentation.uiAutomation.executeShellCommand(command).close()

    private fun tick(ms: Long = 600) {
        if (app.mainClock.autoAdvance) app.waitForIdle() else app.mainClock.advanceTimeBy(ms)
        Thread.sleep(ms)
    }

    private fun describe(node: SemanticsNode): String {
        val own = node.config.getOrNull(SemanticsProperties.Text)?.joinToString { it.text }
            ?: node.config.getOrNull(SemanticsProperties.ContentDescription)?.joinToString()
            ?: node.config.getOrNull(SemanticsProperties.TestTag)
        return own ?: node.children.map(::describe).filter { it.isNotBlank() }.joinToString(" ")
    }

    private fun focused() = app.onAllNodes(isFocused()).fetchSemanticsNodes().joinToString(" | ") { describe(it).take(60) }

    private fun shot(name: String) {
        tick()
        Thread.sleep(1_500)
        val file = "%02d-%s".format(++step, name)
        Log.i("TVFOCUS", "$file: [${focused()}]")
        shell("mkdir -p /sdcard/Download/kinora")
        shell("screencap -p /sdcard/Download/kinora/$file.png")
        Thread.sleep(1_000)
    }

    private fun key(code: Int, times: Int = 1) = repeat(times) {
        instrumentation.sendKeyDownUpSync(code)
        tick(400)
    }

    private fun await(found: () -> Boolean) {
        val end = System.currentTimeMillis() + 60_000
        while (!found()) {
            if (System.currentTimeMillis() >= end) {
                shot("blad")
                error("Nie doczekaliśmy się ekranu")
            }
            tick(100)
        }
    }

    private fun waitTag(tag: String) = await { app.onAllNodes(hasTestTag(tag)).fetchSemanticsNodes().isNotEmpty() }

    private fun login() {
        app.onNodeWithTag("server").performTextInput("10.0.2.2")
        app.onNodeWithTag("server").performImeAction()
        waitTag("user")
        app.onNodeWithTag("user").performTextInput("test")
        app.onNodeWithTag("password").performTextInput("test1234")
        app.onNodeWithTag("password").performImeAction()
        val who = app.activity.getString(R.string.who_watches)
        await { app.onAllNodesWithText(who).fetchSemanticsNodes().isNotEmpty() }
        instrumentation.setInTouchMode(false)
    }

    @Test fun remoteControl() {
        shot("serwer")
        key(KeyEvent.KEYCODE_DPAD_DOWN)
        shot("serwer-w-dol")
        login()
        shot("profile")
        app.mainClock.autoAdvance = false
        key(KeyEvent.KEYCODE_DPAD_CENTER)
        waitTag("home")
        tick(3_000)
        shot("start")
        key(KeyEvent.KEYCODE_DPAD_DOWN)
        shot("start-dol-1")
        key(KeyEvent.KEYCODE_DPAD_DOWN)
        shot("start-dol-2")
        key(KeyEvent.KEYCODE_DPAD_RIGHT)
        shot("start-prawo")
        // W przewiniętym rzędzie „w lewo” wraca po jednym kafelku, a nie do menu bocznego.
        val there = mutableListOf(focused())
        for (i in 1..12) {
            key(KeyEvent.KEYCODE_DPAD_RIGHT)
            if (focused() == there.last()) break
            there += focused()
        }
        Log.i("TVFOCUS", "rząd: $there")
        // Karuzela kręci się sama, ale nie może zabrać fokusu z rzędu.
        repeat(25) { tick(1_000) }
        check(focused() == there.last()) { "karuzela zabrała fokus: jest „${focused()}”; rząd: $there" }
        for (tile in there.dropLast(1).reversed()) {
            key(KeyEvent.KEYCODE_DPAD_LEFT)
            check(focused() == tile) { "w lewo: miało być „$tile”, jest „${focused()}”; rząd: $there" }
        }
        key(KeyEvent.KEYCODE_DPAD_CENTER)
        tick(3_000)
        shot("wybrane")
        key(KeyEvent.KEYCODE_DPAD_CENTER)
        tick(2_000)
        shot("wybrane-2")
        tick(8_000)
        shot("po-chwili")
        key(KeyEvent.KEYCODE_DPAD_RIGHT)
        shot("prawo")
        key(KeyEvent.KEYCODE_BACK)
        shot("wstecz-1")
        key(KeyEvent.KEYCODE_BACK)
        shot("wstecz-2")
        check(focused() == app.activity.getString(R.string.watch_now)) { "po powrocie na start fokus jest na „${focused()}”" }
        key(KeyEvent.KEYCODE_DPAD_LEFT, 8)
        shot("menu-boczne")
        key(KeyEvent.KEYCODE_DPAD_DOWN, 3)
        shot("menu-ustawienia")
        key(KeyEvent.KEYCODE_DPAD_CENTER)
        shot("ustawienia")
        key(KeyEvent.KEYCODE_DPAD_RIGHT)
        shot("ustawienia-prawo")
        key(KeyEvent.KEYCODE_DPAD_DOWN)
        key(KeyEvent.KEYCODE_DPAD_CENTER)
        shot("ustawienia-sekcja")
        // PIN wpisany samym pilotem: fokus zaczyna na „1”.
        key(KeyEvent.KEYCODE_DPAD_DOWN)
        key(KeyEvent.KEYCODE_DPAD_CENTER)
        shot("pin")
        key(KeyEvent.KEYCODE_DPAD_CENTER, 8)
        shot("pin-ustawiony")

        // Język zmieniany raz za razem: fokus zostaje na przycisku, więc OK nie trafia w „Konto i profile”.
        app.onNodeWithText(app.activity.getString(R.string.set_language)).performSemanticsAction(SemanticsActions.RequestFocus)
        tick()
        key(KeyEvent.KEYCODE_DPAD_CENTER)
        key(KeyEvent.KEYCODE_DPAD_DOWN)
        val before = app.activity
        for (language in listOf("Polski", "English", "Deutsch")) {
            key(KeyEvent.KEYCODE_DPAD_CENTER)
            await { app.onAllNodesWithText(language).fetchSemanticsNodes().isNotEmpty() }
            tick(2_000)
            shot("jezyk-$language")
            check(focused() == language) { "po zmianie języka na „$language” fokus jest na „${focused()}”" }
        }
        check(app.activity === before) { "zmiana języka utworzyła aktywność od nowa" }
        // Zmiana konfiguracji z zewnątrz nie może przywrócić języka systemu (Android przed 13).
        shell("cmd uimode night yes")
        tick(3_000)
        check(focused() == "Deutsch") { "po zmianie konfiguracji fokus jest na „${focused()}”" }
        check(app.activity.getString(R.string.settings) == "Einstellungen") { "po zmianie konfiguracji wrócił język systemu" }

        // Aktywność utworzona od nowa z innego powodu: zostajemy w ustawieniach, z tym samym językiem.
        app.activityRule.scenario.recreate()
        await { app.onAllNodesWithText("Sprache der App").fetchSemanticsNodes().isNotEmpty() }
        shot("po-odtworzeniu")

        // Klawiatura otwiera się w polu tekstowym, a po wyjściu z niego nie wraca przy zmianie atrybutów okna (Android 11).
        app.onNodeWithText(app.activity.getString(R.string.discover)).performSemanticsAction(SemanticsActions.OnClick)
        await { app.onAllNodes(hasSetTextAction()).fetchSemanticsNodes().isNotEmpty() }
        // Wczytana lista zabiera fokus na pierwszy plakat, więc wchodzimy w pole dopiero po niej.
        await { focused().contains("NEU") }
        app.onNode(hasSetTextAction()).performSemanticsAction(SemanticsActions.RequestFocus)
        await { keyboardVisible() }
        shot("szukanie")
        key(KeyEvent.KEYCODE_BACK)
        await { !keyboardVisible() }
        app.onNodeWithText(app.activity.getString(R.string.settings)).performSemanticsAction(SemanticsActions.OnClick)
        tick(1_000)
        for (on in listOf(true, false)) {
            app.runOnUiThread { app.activity.window.run { if (on) addFlags(FLAG_SECURE) else clearFlags(FLAG_SECURE) } }
            tick(2_500)
            check(!keyboardVisible()) { "klawiatura wróciła bez pola tekstowego" }
        }
    }

    private fun keyboardVisible(): Boolean {
        var visible = false
        app.runOnUiThread { visible = ViewCompat.getRootWindowInsets(app.activity.window.decorView)?.isVisible(WindowInsetsCompat.Type.ime()) == true }
        return visible
    }
}
