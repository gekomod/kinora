package pl.kinora

import android.graphics.Bitmap
import androidx.compose.ui.test.hasAnyAncestor
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.junit4.createAndroidComposeRule
import androidx.compose.ui.test.onAllNodesWithContentDescription
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performImeAction
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTouchInput
import androidx.test.platform.app.InstrumentationRegistry
import java.io.File
import org.junit.Assert.assertSame
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import pl.kinora.data.Updates
import pl.kinora.ui.Saver
import org.junit.rules.ExternalResource

/** Przejście przez całą aplikację z prawdziwym serwerem Jellyfin (scripts/jellyfin-test.sh). */
class ScreensTest {
    // Zrzuty po polsku: język ustawiamy przed uruchomieniem aktywności.
    @get:Rule(order = 0) val polish = object : ExternalResource() {
        override fun before() {
            Updates.source = ""  // okno z nową wersją zasłoniłoby ekrany
            InstrumentationRegistry.getInstrumentation().uiAutomation
                .executeShellCommand("cmd locale set-app-locales pl.kinora --locales pl-PL").close()
            Thread.sleep(2_000)
        }
    }

    @get:Rule(order = 1) val app = createAndroidComposeRule<MainActivity>()

    private val instrumentation = InstrumentationRegistry.getInstrumentation()

    private fun shot(name: String) {
        if (app.mainClock.autoAdvance) app.waitForIdle() else app.mainClock.advanceTimeBy(500)
        Thread.sleep(2_500)
        val dir = File("/sdcard/Download/kinora")
        instrumentation.uiAutomation.executeShellCommand("mkdir -p ${dir.path}").close()
        instrumentation.uiAutomation.executeShellCommand("screencap -p ${dir.path}/$name.png").close()
        Thread.sleep(1_500)
    }

    // waitUntil nie przesuwa zegara przy autoAdvance = false, więc robimy to sami.
    private fun await(found: () -> Boolean) {
        val end = System.currentTimeMillis() + 60_000
        while (true) {
            if (!app.mainClock.autoAdvance) app.mainClock.advanceTimeBy(100)
            if (found()) return
            if (System.currentTimeMillis() >= end) {
                shot("blad")
                error("Nie doczekaliśmy się ekranu")
            }
            Thread.sleep(100)
        }
    }

    private fun waitTag(tag: String) = await { app.onAllNodes(hasTestTag(tag)).fetchSemanticsNodes().isNotEmpty() }

    private fun waitText(text: String) = await { app.onAllNodesWithText(text).fetchSemanticsNodes().isNotEmpty() }

    private fun pin(digits: String) = digits.forEach {
        app.onNode(hasText(it.toString()) and hasAnyAncestor(hasTestTag("pin"))).performClick()
        if (!app.mainClock.autoAdvance) app.mainClock.advanceTimeBy(100)
    }

    private fun text(id: Int) = app.activity.getString(id)

    @Test fun loginBrowseAndPlay() {
        // Jednorazowa podpowiedź o pełnym ekranie przejęłaby przyciski testu.
        instrumentation.uiAutomation.executeShellCommand("settings put secure immersive_mode_confirmations confirmed").close()
        // Baner sam się przewija, więc zegar testu nie może czekać na bezczynność w nieskończoność.
        shot("1-serwer")
        app.onNodeWithTag("server").performTextInput("10.0.2.2")
        app.onNodeWithTag("server").performImeAction()
        waitTag("user")
        app.onNodeWithTag("user").performTextInput("test")
        app.onNodeWithTag("password").performTextInput("test1234")
        shot("2-logowanie")
        app.onNodeWithTag("password").performImeAction()
        waitText(text(R.string.who_watches))
        shot("3-profile")
        app.mainClock.autoAdvance = false
        app.onNodeWithContentDescription("test").performClick()
        app.mainClock.advanceTimeBy(500)
        waitTag("home")
        app.mainClock.advanceTimeBy(1_000)
        shot("4-start")
        app.onAllNodesWithContentDescription(text(R.string.details)).onFirst().performClick()
        app.mainClock.autoAdvance = true
        waitTag("detail")
        shot("5-szczegoly")
        app.onNodeWithText(text(R.string.watch_now)).performClick()
        app.mainClock.autoAdvance = false
        app.mainClock.advanceTimeBy(500)
        waitTag("seek")
        // Film gra: wygaszacz nie może się włączyć, choć nikt nic nie robi.
        app.runOnUiThread { Saver.delayMs = 3_000; Saver.activity() }
        // Czekamy, aż mpv załaduje plik i ruszy.
        Thread.sleep(8_000)
        app.mainClock.advanceTimeBy(1_000)
        shot("6-odtwarzacz")
        assertTrue("Wygaszacz w czasie filmu", app.onAllNodes(hasTestTag("saver")).fetchSemanticsNodes().isEmpty())
        app.runOnUiThread { Saver.delayMs = 120_000 }
        app.onNodeWithTag("seek").performTouchInput { down(center); up() }
        app.mainClock.advanceTimeBy(1_000)
        Thread.sleep(3_000)
        app.mainClock.advanceTimeBy(1_000)
        shot("7-po-przewinieciu")
        // Film testowy ma 10 minut; po dotknięciu środka paska pozycja musi być około 5:00.
        val moved = app.onAllNodes(androidx.compose.ui.test.hasText("5:", substring = true)).fetchSemanticsNodes()
        assertTrue("Pasek nie przewinął filmu", moved.isNotEmpty())

        // Powrót z odtwarzacza i szczegółów, potem biblioteka „Bajki”.
        app.mainClock.autoAdvance = true
        app.onNodeWithContentDescription(text(R.string.back)).performClick()
        waitTag("detail")
        app.onNodeWithContentDescription(text(R.string.back)).performClick()
        waitTag("home")
        app.mainClock.autoAdvance = false
        shot("8-start-po-ogladaniu")
        app.onNodeWithText(text(R.string.library)).performClick()
        app.mainClock.autoAdvance = true
        waitTag("library")
        app.onAllNodesWithText("Bajki").onFirst().performClick()
        waitText("Wesoła Łąka")
        shot("9-bajki")
        app.onNodeWithContentDescription(text(R.string.list_view)).performClick()
        shot("10-bajki-lista")

        // Zwiastun: przycisk pojawia się w karcie filmu.
        app.onAllNodesWithText("Big Buck Bunny").onFirst().performClick()
        waitText(text(R.string.trailer))
        shot("11-karta-ze-zwiastunem")
        app.onNodeWithText(text(R.string.trailer)).performClick()
        waitTag("trailer")
        Thread.sleep(20_000)
        shot("12-zwiastun")

        // Karta serialu.
        app.onNodeWithContentDescription(text(R.string.back)).performClick()
        waitTag("detail")
        app.onNodeWithContentDescription(text(R.string.back)).performClick()
        waitTag("library")
        app.onAllNodesWithText("Seriale").onFirst().performClick()
        waitText("Testowi Odkrywcy")
        app.onAllNodesWithText("Testowi Odkrywcy").onFirst().performClick()
        waitText("1. Niespodziewane moce")
        shot("13-serial")
        app.onNodeWithTag("detail").performScrollToNode(hasText(text(R.string.user_rating)))
        shot("14-serial-dol")
        app.runOnUiThread { app.activity.onBackPressedDispatcher.onBackPressed() }
        waitTag("library")
        app.onNodeWithText(text(R.string.settings)).performClick()
        waitText(text(R.string.set_playback))
        shot("15-ustawienia")

        // Bezczynność: wygaszacz, a pierwszy przycisk tylko go zamyka.
        app.mainClock.autoAdvance = false
        app.runOnUiThread { Saver.delayMs = 2_000; Saver.activity() }
        waitTag("saver")
        // Zdjęcie i tytuł z serwera (tło ma tu tylko serial), nie sam napis KINORA.
        waitText("Testowi Odkrywcy")
        app.mainClock.advanceTimeBy(3_000)
        shot("15b-wygaszacz")
        app.runOnUiThread { Saver.delayMs = 120_000 }
        instrumentation.sendKeyDownUpSync(android.view.KeyEvent.KEYCODE_DPAD_UP)
        await { app.onAllNodes(hasTestTag("saver")).fetchSemanticsNodes().isEmpty() }
        app.mainClock.autoAdvance = true

        // PIN: ustawienie, błędny kod, wejście właściwym.
        app.onNodeWithText(text(R.string.pin_title)).performClick()
        app.onNodeWithText(text(R.string.pin_set)).performClick()
        pin("1234")
        waitText(text(R.string.pin_repeat))
        pin("1234")
        waitText(text(R.string.pin_on))
        shot("16-pin-ustawiony")
        app.onNodeWithText(text(R.string.set_account)).performClick()
        waitText(text(R.string.who_watches))
        app.onNodeWithContentDescription("test").performClick()
        waitTag("pin")
        pin("9999")
        waitText(text(R.string.pin_wrong))
        shot("17-pin-bledny")
        app.mainClock.autoAdvance = false
        pin("1234")
        waitTag("home")

        // Zmiana języka podmienia teksty na miejscu, bez tworzenia aktywności od nowa.
        val before = app.activity
        app.onNodeWithText(text(R.string.settings)).performClick()
        waitText(text(R.string.set_playback))
        app.mainClock.autoAdvance = true
        app.onNodeWithText(text(R.string.set_language)).performScrollTo().performClick()
        app.onNodeWithText("Polski").performScrollTo().performClick()
        waitText("App language")
        // Sekcja języka zostaje otwarta.
        waitText("English")
        app.onNodeWithText("English").performScrollTo().performClick()
        waitText("Deutsch")
        assertSame("Aktywność powstała od nowa", before, app.activity)
        shot("18-zmiana-jezyka")
    }
}
