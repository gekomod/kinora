package pl.kinora.data

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class QualityTest {
    private fun video(width: Int, codec: String = "h264") = MediaStream(type = "Video", width = width, codec = codec)

    @Test fun startsWithOriginalUnlessTooBig() {
        assertNull(startWidth("", 0, video(1920)))
        assertEquals(1920, startWidth("", 0, video(3840, "hevc")))
        assertEquals("zapamiętane klatkowanie", 1280, startWidth("", 1280, video(1920)))
        assertNull(startWidth("", 1280, video(1280)))
        assertNull(startWidth("original", 1280, video(3840)))
        assertEquals(1280, startWidth("720", 0, video(1920)))
        assertNull(startWidth("", 0, null))
    }

    @Test fun stepsDownUntilNothingLighter() {
        assertEquals(1920, lowerWidth(null, video(3840, "hevc")))
        assertEquals(1920, lowerWidth(null, video(1920, "hevc")))
        assertEquals(1280, lowerWidth(null, video(1920)))
        assertEquals(1280, lowerWidth(1920, video(3840, "hevc")))
        assertNull(lowerWidth(1280, video(3840, "hevc")))
        assertNull(lowerWidth(null, video(1280)))
    }

    @Test fun stutterNeedsManyLostFramesInSteadyPlayback() {
        fun lost(perSecond: Int, steady: (Int) -> Boolean = { true }): Boolean {
            val meter = StutterMeter()
            return (1..30).any { meter.tick(it * perSecond.toLong(), steady(it)) }
        }
        assertTrue(lost(5))
        assertFalse(lost(1))
        assertFalse("ciągłe przewijanie", lost(5) { it % 8 != 0 })
    }

    @Test fun picksSubtitlesAndAudio() {
        val all = listOf(
            MediaStream(type = "Audio", index = 1, language = "eng", isDefault = true), MediaStream(type = "Audio", index = 2, language = "pol"),
        )
        assertEquals(2, firstAudio(all, "", "pl"))
        assertNull(firstAudio(all, "file", "pl"))
        val subs = listOf(MediaStream(type = "Subtitle", index = 3, language = "eng", isDefault = true), MediaStream(type = "Subtitle", index = 4, language = "pol"))
        assertEquals(3, firstSubtitle(subs, "")?.index)
        assertEquals(4, firstSubtitle(subs, "pl")?.index)
        assertNull(firstSubtitle(subs, "no"))
    }
}
