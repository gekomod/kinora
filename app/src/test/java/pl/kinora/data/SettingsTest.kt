package pl.kinora.data

import org.junit.Assert.assertEquals
import org.junit.Test

class SettingsTest {
    @Test
    fun `dźwięk domyślnie w języku aplikacji`() {
        assertEquals("pol,pl", playerOptions("", "", false, "pl")["alang"])
        assertEquals("eng,en", playerOptions("en", "", false, "pl")["alang"])
        assertEquals(emptyMap<String, String>(), playerOptions("file", "", false, "pl"))
        assertEquals(emptyMap<String, String>(), playerOptions("", "", false, "fr"))
    }
}
