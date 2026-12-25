package pl.kinora.data

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
data class Profile(
    val server: String,
    val userId: String,
    val userName: String,
    val token: String,
    val imageTag: String? = null,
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
    @SerialName("SeriesName") val seriesName: String? = null,
    @SerialName("ParentIndexNumber") val season: Int? = null,
    @SerialName("IndexNumber") val episode: Int? = null,
    @SerialName("ImageTags") val imageTags: Map<String, String> = emptyMap(),
    @SerialName("BackdropImageTags") val backdropTags: List<String> = emptyList(),
    @SerialName("ParentLogoItemId") val parentLogoItemId: String? = null,
    @SerialName("ParentBackdropItemId") val parentBackdropItemId: String? = null,
    @SerialName("UserData") val userData: UserData? = null,
    @SerialName("MediaSources") val mediaSources: List<MediaSource> = emptyList(),
) {
    val resumeTicks: Long get() = userData?.positionTicks ?: 0
    val isPlayable: Boolean get() = type == "Movie" || type == "Episode" || type == "Video"
    val isFolder: Boolean get() = type == "BoxSet" || type == "Folder" || type == "CollectionFolder"
    val isVideoLibrary: Boolean get() = collectionType in setOf(null, "movies", "tvshows", "boxsets", "homevideos", "mixed")
    val label: String
        get() = if (type == "Episode") "${seriesName.orEmpty()} · S${season ?: 0}:O${episode ?: 0} $name" else name
}

@Serializable
data class UserData(@SerialName("PlaybackPositionTicks") val positionTicks: Long = 0, @SerialName("Played") val played: Boolean = false)

@Serializable
data class MediaSource(@SerialName("Id") val id: String, @SerialName("MediaStreams") val streams: List<MediaStream> = emptyList())

@Serializable
data class MediaStream(
    @SerialName("Type") val type: String = "",
    @SerialName("IsExternal") val isExternal: Boolean = false,
    @SerialName("DeliveryUrl") val deliveryUrl: String? = null,
    @SerialName("Index") val index: Int = 0,
    @SerialName("Codec") val codec: String? = null,
    @SerialName("Language") val language: String? = null,
    @SerialName("DisplayTitle") val title: String? = null,
)

const val TICKS_PER_SECOND = 10_000_000L

fun formatTime(seconds: Long): String {
    val s = seconds.coerceAtLeast(0)
    return if (s >= 3600) "%d:%02d:%02d".format(s / 3600, s / 60 % 60, s % 60) else "%d:%02d".format(s / 60, s % 60)
}
