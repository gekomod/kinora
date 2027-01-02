package pl.kinora.data

import java.time.Duration
import java.time.Instant
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
data class Profile(
    val server: String,
    val userId: String,
    val userName: String,
    val token: String,
    val imageTag: String? = null,
    /** Skrót PIN-u; null = profil bez blokady. */
    val pin: String? = null,
)

@Serializable
data class AuthResult(
    @SerialName("AccessToken") val accessToken: String,
    @SerialName("User") val user: User,
)

@Serializable
data class User(
    @SerialName("Id") val id: String,
    @SerialName("Name") val name: String,
    @SerialName("PrimaryImageTag") val imageTag: String? = null,
)

@Serializable
data class ItemList(@SerialName("Items") val items: List<Item> = emptyList(), @SerialName("TotalRecordCount") val total: Int = 0)

@Serializable
data class Item(
    @SerialName("Id") val id: String,
    @SerialName("Name") val name: String = "",
    @SerialName("Type") val type: String = "",
    @SerialName("CollectionType") val collectionType: String? = null,
    @SerialName("Overview") val overview: String? = null,
    @SerialName("ProductionYear") val year: Int? = null,
    @SerialName("RunTimeTicks") val runTimeTicks: Long? = null,
    @SerialName("SeriesId") val seriesId: String? = null,
    @SerialName("SeasonId") val seasonId: String? = null,
    @SerialName("SeriesName") val seriesName: String? = null,
    @SerialName("ParentIndexNumber") val season: Int? = null,
    @SerialName("IndexNumber") val episode: Int? = null,
    @SerialName("ImageTags") val imageTags: Map<String, String> = emptyMap(),
    @SerialName("BackdropImageTags") val backdropTags: List<String> = emptyList(),
    @SerialName("ParentLogoItemId") val parentLogoItemId: String? = null,
    @SerialName("ParentBackdropItemId") val parentBackdropItemId: String? = null,
    @SerialName("UserData") val userData: UserData? = null,
    @SerialName("Genres") val genres: List<String> = emptyList(),
    @SerialName("CommunityRating") val rating: Double? = null,
    @SerialName("OfficialRating") val officialRating: String? = null,
    @SerialName("ProductionLocations") val locations: List<String> = emptyList(),
    @SerialName("People") val people: List<Person> = emptyList(),
    @SerialName("OriginalTitle") val originalTitle: String? = null,
    @SerialName("RemoteTrailers") val remoteTrailers: List<RemoteTrailer> = emptyList(),
    @SerialName("DateCreated") val dateCreated: String? = null,
    @SerialName("DateLastMediaAdded") val lastMediaAdded: String? = null,
    @SerialName("MediaSources") val mediaSources: List<MediaSource> = emptyList(),
) {
    val resumeTicks: Long get() = userData?.positionTicks ?: 0
    val isPlayable: Boolean get() = type == "Movie" || type == "Episode" || type == "Video"
    val isFolder: Boolean get() = type == "BoxSet" || type == "Folder" || type == "CollectionFolder"
    val isVideoLibrary: Boolean get() = collectionType in setOf(null, "movies", "tvshows", "boxsets", "homevideos", "mixed")
    val label: String
        get() = if (type == "Episode") "${seriesName.orEmpty()} · S${season ?: 0}:${episodeLetter()}${episode ?: 0} $name" else name
}

@Serializable
data class UserData(@SerialName("PlaybackPositionTicks") val positionTicks: Long = 0, @SerialName("Played") val played: Boolean = false, @SerialName("IsFavorite") val favorite: Boolean = false)

@Serializable
data class MediaSource(@SerialName("Id") val id: String, @SerialName("MediaStreams") val streams: List<MediaStream> = emptyList())

@Serializable
data class PlaybackInfo(
    @SerialName("MediaSources") val sources: List<PreparedSource> = emptyList(),
    @SerialName("PlaySessionId") val session: String? = null,
)

@Serializable
data class PreparedSource(@SerialName("TranscodingUrl") val transcodingUrl: String? = null)

/** Napisy znalezione przez serwer (wtyczkę, np. OpenSubtitles), jeszcze niepobrane. */
@Serializable
data class RemoteSubtitle(
    @SerialName("Id") val id: String,
    @SerialName("Name") val name: String = "",
    @SerialName("DownloadCount") val downloads: Int? = null,
    @SerialName("IsHashMatch") val matchesFile: Boolean? = null,
)

@Serializable
data class MediaStream(
    @SerialName("Type") val type: String = "",
    @SerialName("IsExternal") val isExternal: Boolean = false,
    @SerialName("DeliveryUrl") val deliveryUrl: String? = null,
    @SerialName("Index") val index: Int = 0,
    @SerialName("Path") val path: String? = null,
    @SerialName("Codec") val codec: String? = null,
    @SerialName("Language") val language: String? = null,
    @SerialName("DisplayTitle") val title: String? = null,
    @SerialName("Width") val width: Int? = null,
    @SerialName("VideoRangeType") val range: String? = null,
    @SerialName("IsDefault") val isDefault: Boolean = false,
    @SerialName("IsTextSubtitleStream") val isText: Boolean = false,
)

/** Tytuł spoza biblioteki. [status]: null (można poprosić), "new", "accepted", "rejected" albo "done". */
@Serializable
data class Ask(
    @SerialName("Id") val id: Long? = null,
    @SerialName("TmdbId") val tmdbId: Int,
    @SerialName("Series") val series: Boolean = false,
    @SerialName("Title") val title: String = "",
    @SerialName("Year") val year: Int? = null,
    @SerialName("Overview") val overview: String? = null,
    @SerialName("Poster") val poster: String? = null,
    @SerialName("Status") val status: String? = null,
    @SerialName("ItemId") val itemId: String? = null,
) {
    /** Film i serial mogą mieć w TMDB ten sam numer. */
    val key: String get() = (if (series) "s" else "m") + tmdbId
    val name: String get() = if (year == null) title else "$title ($year)"
}

@Serializable
data class AskList(@SerialName("Items") val items: List<Ask> = emptyList())

@Serializable
data class Segment(
    @SerialName("Type") val type: String = "",
    @SerialName("StartTicks") val startTicks: Long = 0,
    @SerialName("EndTicks") val endTicks: Long = 0,
)

@Serializable
data class SegmentList(@SerialName("Items") val items: List<Segment> = emptyList())

/** Czołówka odcinka, w sekundach. */
data class Intro(val start: Double, val end: Double) {
    /** W ostatnich dwóch sekundach nie ma już czego pomijać. */
    fun shownAt(position: Double) = position >= start && position < end - 2
}

@Serializable
data class RemoteTrailer(@SerialName("Url") val url: String = "")

@Serializable
data class Person(
    @SerialName("Id") val id: String = "",
    @SerialName("Name") val name: String = "",
    @SerialName("Role") val role: String? = null,
    @SerialName("PrimaryImageTag") val imageTag: String? = null,
)

@Serializable
data class ServerInfo(@SerialName("Id") val id: String, @SerialName("Version") val version: String = "")

@Serializable
data class QuickConnect(
    @SerialName("Secret") val secret: String = "",
    @SerialName("Code") val code: String = "",
    @SerialName("Authenticated") val authenticated: Boolean = false,
)

/** „Odcinek”, „Episode”, „Folge”. */
fun episodeLetter(language: String = java.util.Locale.getDefault().language) = when (language) {
    "pl" -> "O"
    "de" -> "F"
    else -> "E"
}

/** "1 h 32 min" albo "48 min". */
fun formatDuration(ticks: Long): String {
    val minutes = ticks / TICKS_PER_SECOND / 60
    return if (minutes >= 60) "${minutes / 60} h ${minutes % 60} min" else "$minutes min"
}

/** Plakietki jakości liczone z prawdziwych strumieni pliku. */
fun Item.badges(): List<String> {
    val streams = mediaSources.firstOrNull()?.streams.orEmpty()
    val video = streams.firstOrNull { it.type == "Video" }
    val width = video?.width ?: 0
    return listOfNotNull(
        when { width >= 3200 -> "4K UHD"; width >= 1800 -> "Full HD"; width >= 1200 -> "HD"; else -> null },
        video?.range?.takeIf { it != "SDR" && it != "Unknown" }?.let { if (it.startsWith("DOVI")) "Dolby Vision" else it.replace("Plus", "+") },
        "Dolby Atmos".takeIf { streams.any { s -> s.type == "Audio" && s.title?.contains("Atmos", true) == true } },
    )
}

enum class Sort(val by: String, val order: String) {
    NAME("SortName", "Ascending"),
    ADDED("DateCreated", "Descending"),
    YEAR("PremiereDate,SortName", "Descending"),
    RATING("CommunityRating,SortName", "Descending"),
}

enum class Filter(val api: String?) { ALL(null), UNWATCHED("IsUnplayed"), STARTED("IsResumable"), FAVORITE("IsFavorite") }

/** "PL-7" albo "7" -> "7+"; inne oznaczenia (np. PG-13) bez zmian. */
fun ageLabel(rating: String?): String? {
    val value = rating?.trim()?.takeIf { it.isNotEmpty() } ?: return null
    val number = value.removePrefix("PL-").removeSuffix("+")
    return if (number.toIntOrNull() != null) "$number+" else value
}

/** Procent obejrzenia albo null, gdy nie ma czego pokazać. */
fun Item.watchedPercent(): Int? {
    val run = runTimeTicks ?: return null
    if (run <= 0 || resumeTicks <= 0) return null
    return (resumeTicks * 100 / run).toInt().coerceIn(1, 99)
}

const val NEW_DAYS = 14L

/** Dodane w ostatnich dwóch tygodniach (serial: nowe odcinki) i jeszcze nieobejrzane. */
fun Item.isNew(now: Instant = Instant.now()): Boolean {
    if (userData?.played == true || resumeTicks > 0) return false
    val added = (lastMediaAdded ?: dateCreated)?.let { runCatching { Instant.parse(it) }.getOrNull() } ?: return false
    return Duration.between(added, now).toDays() < NEW_DAYS
}

/** Następny odcinek w sezonie albo null po ostatnim. */
fun List<Item>.after(id: String): Item? = indexOfFirst { it.id == id }.takeIf { it >= 0 }?.let { getOrNull(it + 1) }

const val TICKS_PER_SECOND = 10_000_000L

fun formatTime(seconds: Long): String {
    val s = seconds.coerceAtLeast(0)
    return if (s >= 3600) "%d:%02d:%02d".format(s / 3600, s / 60 % 60, s % 60) else "%d:%02d".format(s / 60, s % 60)
}

// PIN to blokada przed dziećmi, a nie szyfrowanie: tokeny i tak leżą w prywatnej pamięci aplikacji.
private fun pinHash(userId: String, pin: String) = java.security.MessageDigest.getInstance("SHA-256")
    .digest("$userId:$pin".toByteArray()).joinToString("") { "%02x".format(it) }

fun Profile.withPin(newPin: String?) = copy(pin = newPin?.let { pinHash(userId, it) })

fun Profile.pinMatches(entered: String) = pin == null || pin == pinHash(userId, entered)
