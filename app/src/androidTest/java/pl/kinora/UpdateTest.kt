package pl.kinora

import android.view.KeyEvent
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.isFocused
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.createAndroidComposeRule
import androidx.test.platform.app.InstrumentationRegistry
import java.io.File
import java.security.MessageDigest
import okhttp3.mockwebserver.Dispatcher
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okhttp3.mockwebserver.RecordedRequest
import okio.Buffer
import org.junit.Rule
import org.junit.Test
import org.junit.rules.ExternalResource
import pl.kinora.data.Updates

/** Okno z nową wersją: samym pilotem aż do instalatora systemu. Jako nową wersję podaje własny plik aplikacji. */
class UpdateTest {
    private val instrumentation = InstrumentationRegistry.getInstrumentation()

    @get:Rule(order = 0) val github = object : ExternalResource() {
        val server = MockWebServer()
        override fun before() {
            val apk = File(instrumentation.targetContext.applicationInfo.sourceDir).readBytes()
            val sha = MessageDigest.getInstance("SHA-256").digest(apk).joinToString("") { "%02x".format(it) }
            server.dispatcher = object : Dispatcher() {
                override fun dispatch(request: RecordedRequest) =
                    if (request.path == "/latest") {
                        MockResponse().setBody("""{"tag_name":"v0.1.99999","assets":[{"name":"kinora-universal.apk","browser_download_url":"${server.url("/a.apk")}","digest":"sha256:$sha"}]}""")
                    } else MockResponse().setBody(Buffer().write(apk))
            }
            server.start()
            Updates.source = server.url("/latest").toString()
        }
        override fun after() {
            Updates.source = ""
            server.shutdown()
        }
    }

    @get:Rule(order = 1) val app = createAndroidComposeRule<MainActivity>()

    private fun shot(name: String) {
        Thread.sleep(1_500)
        instrumentation.uiAutomation.executeShellCommand("mkdir -p /sdcard/Download/kinora").close()
        instrumentation.uiAutomation.executeShellCommand("screencap -p /sdcard/Download/kinora/$name.png").close()
        Thread.sleep(1_500)
    }

    @Test fun offerAndInstaller() {
        app.waitUntil(30_000) { app.onAllNodes(hasTestTag("update")).fetchSemanticsNodes().isNotEmpty() }
        instrumentation.setInTouchMode(false)
        app.waitForIdle()
        shot("90-nowa-wersja")
        val now = app.activity.getString(R.string.update_now)
        // Zawsze, bo przed Androidem 13 pierwszy klawisz tylko wyprowadza okno z trybu dotyku. Przycisk jest skrajny, więc fokus nie ucieknie.
        instrumentation.sendKeyDownUpSync(KeyEvent.KEYCODE_DPAD_RIGHT)
        app.waitUntil(10_000) { app.onAllNodes(isFocused() and hasText(now)).fetchSemanticsNodes().isNotEmpty() }
        instrumentation.sendKeyDownUpSync(KeyEvent.KEYCODE_DPAD_CENTER)
        val end = System.currentTimeMillis() + 60_000
        var front = "pl.kinora"
        while (front == "pl.kinora" && System.currentTimeMillis() < end) {
            Thread.sleep(500)
            front = instrumentation.uiAutomation.rootInActiveWindow?.packageName?.toString() ?: front
        }
        shot("91-instalator")
        check(front.contains("packageinstaller") || front.contains("settings")) { "miał się otworzyć instalator, jest $front" }
    }
}
