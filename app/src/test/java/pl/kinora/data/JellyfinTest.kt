package pl.kinora.data

import kotlinx.coroutines.test.runTest
import okhttp3.mockwebserver.MockResponse
import okhttp3.mockwebserver.MockWebServer
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test

class JellyfinTest {
    private val server = MockWebServer()
    private val device = Device("Telefon Żółć \"x\"", "id1", "0.1")

    @Before fun start() = server.start()
    @After fun stop() = server.shutdown()

    private fun base() = server.url("/jellyfin").toString()

    @Test fun serverAddressIsNormalized() {
        assertEquals("http://dom.local:8096", normalizeServer(" dom.local:8096/ "))
        assertEquals("https://x.pl/jellyfin", normalizeServer("https://x.pl/jellyfin/"))
        assertNull(normalizeServer("   "))
        assertNull(normalizeServer("ftp://x"))
    }

    @Test fun loginKeepsSubpathAndSendsAsciiHeader() = runTest {
        server.enqueue(MockResponse().setBody("""{"AccessToken":"t","User":{"Id":"u","Name":"Ala","Extra":1}}"""))
        val profile = Jellyfin(base(), device).login("Ala", "haslo")
        val request = server.takeRequest()
        assertEquals("/jellyfin/Users/AuthenticateByName", request.path)
        assertTrue(request.getHeader("Authorization")!!.contains("Device=\"Telefon  x\""))
        assertEquals("t", profile.token)
        assertEquals("u", profile.userId)
    }

    @Test fun expiredTokenSurfacesAs401() = runTest {
        server.enqueue(MockResponse().setResponseCode(401))
        val error = runCatching { Jellyfin(base(), device, "old", "u").views() }.exceptionOrNull()
        assertEquals(401, (error as HttpError).code)
    }

    @Test fun streamIsAlwaysStaticAndHasNoToken() {
        val url = Jellyfin("http://h", device, "secret", "u").streamUrl("i", "m")
        assertEquals("http://h/Videos/i/stream?static=true&mediaSourceId=m", url)
    }

    @Test fun missingArtworkGivesNull() {
        val api = Jellyfin("http://h", device)
        val bare = Item(id = "i")
        assertNull(api.logo(bare))
        assertNull(api.backdrop(bare))
        assertNull(api.poster(bare))
        assertTrue(api.logo(Item(id = "e", parentLogoItemId = "s"))!!.startsWith("http://h/Items/s/Images/Logo"))
    }

    @Test fun progressReportSaysDirectPlay() = runTest {
        server.enqueue(MockResponse().setResponseCode(204))
        Jellyfin(base(), device, "t", "u").report(Jellyfin.Report.STOP, "i", "m", 90 * TICKS_PER_SECOND, false)
        val request = server.takeRequest()
        assertEquals("/jellyfin/Sessions/Playing/Stopped", request.path)
        val body = request.body.readUtf8()
        assertTrue(body.contains("\"PlayMethod\":\"DirectPlay\""))
        assertTrue(body.contains("\"PositionTicks\":900000000"))
    }

    @Test fun serverPreparesSmallerFilm() = runTest {
        server.enqueue(MockResponse().setBody("""{"MediaSources":[{"Id":"m","TranscodingUrl":"/Videos/i/main.m3u8?ApiKey=t"}],"PlaySessionId":"s"}"""))
        val film = Jellyfin(base(), device, "t", "u").transcode("i", "m", 1280, 2)!!
        assertEquals(base() + "/Videos/i/main.m3u8?ApiKey=t", film.url)
        assertEquals("s", film.session)
        val body = server.takeRequest().body.readUtf8()
        assertTrue(body, "\"Property\":\"Width\",\"Value\":\"1280\"" in body && "\"AudioStreamIndex\":2" in body && "\"EnableDirectPlay\":false" in body)
        server.enqueue(MockResponse().setBody("""{"MediaSources":[{"Id":"m"}],"PlaySessionId":"s"}"""))
        assertNull("serwer odmówił", Jellyfin(base(), device, "t", "u").transcode("i", "m", 1280, null))
    }

    @Test fun movieLibraryIsSearchedRecursively() = runTest {
        server.enqueue(MockResponse().setBody("""{"Items":[]}"""))
        Jellyfin(base(), device, "t", "u").browse("lib", "movies")
        val path = server.takeRequest().path!!
        assertTrue(path.contains("recursive=true") && path.contains("includeItemTypes=Movie"))
    }

    private fun subtitles(vararg paths: String) = MockResponse().setBody(
        """{"Id":"i","MediaSources":[{"Id":"m","MediaStreams":[{"Type":"Subtitle","Index":1},""" +
            paths.mapIndexed { n, p -> """{"Type":"Subtitle","IsExternal":true,"Index":${n + 2},"Codec":"subrip","DisplayTitle":"Polski","Path":"$p"}""" }.joinToString(",") + "]}]}",
    )

    @Test fun foundSubtitlesStartWithTheOnesMatchingTheFile() = runTest {
        server.enqueue(MockResponse().setBody("""[{"Id":"a","Name":"A","DownloadCount":5},{"Id":"b","Name":"B","DownloadCount":900,"IsHashMatch":false},{"Id":"c","Name":"C","DownloadCount":null,"IsHashMatch":true}]"""))
        val found = Jellyfin(base(), device, "t", "u").findSubtitles("i", "pl")
        assertEquals("/jellyfin/Items/i/RemoteSearch/Subtitles/pol", server.takeRequest().path)
        assertEquals(listOf("c", "b", "a"), found.map { it.id })
    }

    @Test fun downloadedSubtitleIsRecognizedEvenWhenIndexesShift() = runTest {
        server.enqueue(subtitles("/f.pol.srt"))
        server.enqueue(MockResponse().setResponseCode(204))
        server.enqueue(subtitles("/f.pol.srt"))
        server.enqueue(subtitles("/f.pol.1.srt", "/f.pol.srt"))
        val added = Jellyfin(base(), device, "t", "u").addSubtitle("i", "m", "x_1/2 3", pause = 1)
        assertEquals("/f.pol.1.srt", added!!.path)
        server.takeRequest()
        val request = server.takeRequest()
        assertEquals("POST", request.method)
        assertEquals("/jellyfin/Items/i/RemoteSearch/Subtitles/x_1%2F2%203", request.path)
    }

    @Test fun subtitleThatNeverAppearsGivesNull() = runTest {
        server.enqueue(subtitles("/f.pol.srt"))
        server.enqueue(MockResponse().setResponseCode(204))
        repeat(2) { server.enqueue(subtitles("/f.pol.srt")) }
        assertNull(Jellyfin(base(), device, "t", "u").addSubtitle("i", "m", "x", tries = 2, pause = 1))
    }

    @Test fun missingSubtitlePermissionSurfacesAs403() = runTest {
        server.enqueue(MockResponse().setResponseCode(403))
        val error = runCatching { Jellyfin(base(), device, "t", "u").findSubtitles("i", "de") }.exceptionOrNull()
        assertEquals(403, (error as HttpError).code)
    }

    @Test fun playerHeaderHasNoCommas() {
        assertEquals("MediaBrowser Token=\"abc\"", Jellyfin("http://h", device, "abc").playerAuthorization())
    }

    @Test fun addressWithoutSchemeIsProbed() {
        assertEquals("https://filmy.example.pl", serverCandidates("filmy.example.pl").first())
        assertEquals(listOf("http://192.168.1.5:8096", "https://192.168.1.5:8096"), serverCandidates("192.168.1.5:8096"))
        assertEquals("http://192.168.1.5:8096", serverCandidates("192.168.1.5").first())
        assertTrue("port Kinora-Server", "http://192.168.1.5:8787" in serverCandidates("192.168.1.5"))
        assertEquals(listOf("https://x.pl"), serverCandidates("https://x.pl/"))
        assertTrue(serverCandidates("  ").isEmpty())
    }

    @Test fun badgesComeFromStreams() {
        val item = Item(id = "i", mediaSources = listOf(MediaSource("m", listOf(
            MediaStream(type = "Video", width = 3840, range = "HDR10"),
            MediaStream(type = "Audio", title = "TrueHD Atmos 7.1"),
        ))))
        assertEquals(listOf("4K UHD", "HDR10", "Dolby Atmos"), item.badges())
        assertEquals("1 h 32 min", formatDuration(5520 * TICKS_PER_SECOND))
    }

    @Test fun browseSendsSortFilterAndSearch() = runTest {
        server.enqueue(MockResponse().setBody("""{"Items":[],"TotalRecordCount":7}"""))
        val found = Jellyfin(base(), device, "t", "u")
            .browse(null, null, sort = Sort.ADDED, filter = Filter.UNWATCHED, search = " shrek ")
        val url = server.takeRequest().requestUrl!!
        assertEquals("DateCreated", url.queryParameter("sortBy"))
        assertEquals("IsUnplayed", url.queryParameter("filters"))
        assertEquals("shrek", url.queryParameter("searchTerm"))
        assertEquals("Movie,Series", url.queryParameter("includeItemTypes"))
        assertEquals(7, found.total)
    }

    @Test fun ageAndProgressLabels() {
        assertEquals("7+", ageLabel("PL-7"))
        assertEquals("PG-13", ageLabel("PG-13"))
        assertNull(ageLabel(" "))
        assertEquals(36, Item(id = "i", runTimeTicks = 100, userData = UserData(36)).watchedPercent())
        assertNull(Item(id = "i").watchedPercent())
    }

    @Test fun youtubeIdIsReadFromLinks() {
        assertEquals("aqz-KE-bpKQ", Trailers.videoId("https://www.youtube.com/watch?v=aqz-KE-bpKQ"))
        assertEquals("aqz-KE-bpKQ", Trailers.videoId("https://youtu.be/aqz-KE-bpKQ?t=3"))
        assertNull(Trailers.videoId("https://example.com/watch?v=aqz-KE-bpKQ"))
        assertNull(Trailers.videoId("https://www.youtube.com/watch?v=short"))
    }

    @Test fun searchTakesOnlyMatchingTrailer() {
        fun video(id: String, title: String) =
            """{"videoRenderer":{"videoId":"$id","thumbnail":{},"title":{"runs":[{"text":"$title"}]}}}"""
        val page = video("aaaaaaaaaaa", "Inny film - zwiastun") + video("bbbbbbbbbbb", "Mały Żagiel - cały film") +
            video("ccccccccccc", "MAŁY ŻAGIEL \\u0026 przyjaciele | Zwiastun PL")
        assertEquals("ccccccccccc", Trailers.pick(page, listOf("Mały Żagiel")))
        assertNull(Trailers.pick(page, listOf("Księżycowy Pociąg")))
        assertNull(Trailers.pick(page, listOf("")))
    }

    @Test fun pinLocksProfile() {
        val p = Profile("http://s", "u1", "Ola", "t")
        assertTrue(p.pinMatches("0000"))
        val locked = p.withPin("1234")
        assertTrue(locked.pinMatches("1234"))
        assertTrue(!locked.pinMatches("1235"))
        assertTrue(!locked.pin!!.contains("1234"))
        assertNull(locked.withPin(null).pin)
    }

    @Test fun newBadgeForRecentUnwatched() {
        val now = java.time.Instant.parse("2026-12-25T12:00:00Z")
        val fresh = Item(id = "i", dateCreated = "2026-12-20T10:00:00.0000000Z")
        assertTrue(fresh.isNew(now))
        assertTrue(!fresh.copy(userData = UserData(played = true)).isNew(now))
        assertTrue(!fresh.copy(dateCreated = "2026-11-01T10:00:00Z").isNew(now))
        assertTrue(fresh.copy(dateCreated = "2020-01-01T00:00:00Z", lastMediaAdded = "2026-12-24T00:00:00Z").isNew(now))
        assertTrue(!Item(id = "x").isNew(now))
    }

    @Test fun introIsReadInSeconds() = runTest {
        server.enqueue(MockResponse().setBody("""{"Items":[{"Type":"Outro","StartTicks":1,"EndTicks":2},{"Type":"Intro","StartTicks":120000000,"EndTicks":367500000}],"TotalRecordCount":2}"""))
        val intro = Jellyfin(base(), device, "t", "u").intro("i")!!
        assertEquals("/jellyfin/MediaSegments/i?includeSegmentTypes=Intro", server.takeRequest().path)
        assertEquals(Intro(12.0, 36.75), intro)
        assertEquals(listOf(false, true, true, false), listOf(11.9, 12.0, 34.0, 35.0).map(intro::shownAt))
    }

    @Test fun serverWithoutIntrosOrRequestsIsFine() = runTest {
        val api = Jellyfin(base(), device, "t", "u")
        for (answer in listOf(MockResponse().setResponseCode(404), MockResponse().setBody("<html>"), MockResponse().setResponseCode(500))) {
            server.enqueue(answer)
            assertNull(api.intro("i"))
            server.enqueue(answer)
            assertEquals(emptyList<Ask>(), api.asks("film"))
        }
        server.enqueue(MockResponse().setResponseCode(401))
        assertEquals(401, (runCatching { api.asks("") }.exceptionOrNull() as HttpError).code)
    }

    @Test fun titleIsRequestedAndWithdrawn() = runTest {
        val api = Jellyfin(base(), device, "t", "u")
        server.enqueue(MockResponse().setBody("""{"Items":[{"TmdbId":2,"Series":true,"Title":"Serial","Year":null,"Overview":null,"Poster":null,"Status":null},{"TmdbId":2,"Series":false,"Title":"Film","Year":2023,"Poster":"abc.jpg","Status":"new"}]}"""))
        val found = api.asks(" żółć ")
        assertEquals("/jellyfin/Kinora/Requests/Search?searchTerm=%C5%BC%C3%B3%C5%82%C4%87", server.takeRequest().path)
        assertEquals(listOf("s2", "m2"), found.map { it.key })
        assertEquals(listOf("Serial", "Film (2023)"), found.map { it.name })
        assertNull(api.askPoster(found[0]))
        assertTrue(api.askPoster(found[1])!!.endsWith("/jellyfin/Kinora/Posters/abc.jpg"))
        server.enqueue(MockResponse().setBody("{}"))
        api.ask(found[0])
        assertEquals("""{"TmdbId":2,"Series":true}""", server.takeRequest().body.readUtf8())
        server.enqueue(MockResponse().setResponseCode(204))
        api.withdraw(5)
        val request = server.takeRequest()
        assertEquals("DELETE /jellyfin/Kinora/Requests/5", request.method + " " + request.path)
    }

    @Test fun nextEpisodeInSeason() {
        val season = listOf(Item(id = "1"), Item(id = "2"))
        assertEquals("2", season.after("1")?.id)
        assertNull(season.after("2"))
        assertNull(season.after("?"))
    }

    @Test fun timeFormat() {
        assertEquals("1:05", formatTime(65))
        assertEquals("1:01:01", formatTime(3661))
        assertEquals("0:00", formatTime(-3))
    }

    @Test
    fun `episode letter follows the language`() {
        assertEquals("O", episodeLetter("pl"))
        assertEquals("F", episodeLetter("de"))
        assertEquals("E", episodeLetter("en"))
        assertEquals("E", episodeLetter("fr"))
    }
}
