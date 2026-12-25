package pl.kinora.data

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class IdleClockTest {
    private var now = 0L
    private val clock = IdleClock { now }

    @Test fun odliczaOdOstatniegoDotkniecia() {
        now = 90_000
        assertEquals(30_000L, clock.remaining(120_000))
        clock.touch()
        assertEquals(120_000L, clock.remaining(120_000))
        now += 500_000
        assertEquals(0L, clock.remaining(120_000))
    }

    @Test fun wCzasieOdtwarzaniaNigdyAPoPauzieOdZera() {
        clock.hold()
        now = 10_000_000
        assertNull(clock.remaining(120_000))
        clock.release()
        assertEquals(120_000L, clock.remaining(120_000))
    }

    @Test fun dwaPowodyMuszaZniknacOba() {
        clock.hold()
        clock.hold()
        clock.release()
        assertNull(clock.remaining(120_000))
        clock.release()
        clock.release()
        assertEquals(120_000L, clock.remaining(120_000))
    }
}
