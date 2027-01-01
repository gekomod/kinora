package pl.kinora.data

import java.io.File
import java.nio.file.Files
import java.security.MessageDigest
import kotlinx.coroutines.test.runTest
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import okio.Buffer
import org.junit.After
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test

class UpdatesTest {
    private val server = MockWebServer()
    private val real = Updates.source
    private val dir: File = Files.createTempDirectory("kinora").toFile()
    private val content = ByteArray(700_000) { (it * 31).toByte() }
    private val sha = MessageDigest.getInstance("SHA-256").digest(content).joinToString("") { "%02x".format(it) }

    @Before fun start() {
        server.start()
        Updates.source = server.url("/latest").toString()
    }

    @After fun stop() {
        Updates.source = real
        server.shutdown()
        dir.deleteRecursively()
    }

    private fun release(vararg names: String) = server.enqueue(
        MockResponse().setBody(
            """{"tag_name":"v0.1.90","assets":[${names.joinToString { """{"name":"$it","browser_download_url":"${server.url("/$it")}","digest":"sha256:$sha"}""" }}]}""",
        ),
    )

    @Test fun picksFileForDevice() = runTest {
        release("kinora-universal.apk", "kinora-x86.apk", "kinora-armeabi-v7a.apk")
        val found = Updates.check(84, Updates.files(34, listOf("arm64-v8a", "armeabi-v7a")))!!
        assertEquals(90, found.build)
        assertEquals("0.1.90", found.version)
        assertTrue(found.url.endsWith("/kinora-armeabi-v7a.apk"))
        assertNull(server.takeRequest().getHeader("Authorization"))
        release("kinora-universal.apk")
        assertTrue(Updates.check(84, Updates.files(34, listOf("riscv64")))!!.url.endsWith("/kinora-universal.apk"))
    }

    @Test fun android7GetsOnlyItsOwnFile() = runTest {
        val names = Updates.files(24, listOf("armeabi-v7a", "armeabi"))
        release("kinora-universal.apk", "kinora-armeabi-v7a.apk", "kinora-armeabi-v7a-android7.apk")
        assertTrue(Updates.check(84, names)!!.url.endsWith("/kinora-armeabi-v7a-android7.apk"))
        release("kinora-universal.apk", "kinora-armeabi-v7a.apk")
        assertNull("zwykły plik się nie zainstaluje", Updates.check(84, names))
    }

    @Test fun nothingNewer() = runTest {
        release("kinora-universal.apk")
        assertNull(Updates.check(90, Updates.files(34, emptyList())))
        assertNull("wersja lokalna nie pyta", Updates.check(1, emptyList()))
        release("Kinora.nro")
        assertNull("brak pliku dla Androida", Updates.check(84, Updates.files(34, emptyList())))
        server.enqueue(MockResponse().setBody("<html>"))
        assertTrue(runCatching { Updates.check(84, emptyList()) }.exceptionOrNull() is java.io.IOException)
    }

    @Test fun downloadsOnceAndRejectsWrongFile() = runTest {
        val update = Update(90, "0.1.90", server.url("/a.apk").toString(), sha)
        server.enqueue(MockResponse().setBody("coś innego"))
        assertTrue(runCatching { Updates.download(update, dir) }.isFailure)
        assertEquals(0, dir.list()!!.size)
        server.enqueue(MockResponse().setBody(Buffer().write(content)))
        assertArrayEquals(content, Updates.download(update, dir).readBytes())
        Updates.download(update, dir)
        assertEquals("drugi raz bez pobierania", 2, server.requestCount)
    }
}
