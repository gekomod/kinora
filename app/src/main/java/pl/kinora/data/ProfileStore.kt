package pl.kinora.data

import android.content.Context
import android.os.Build
import java.util.UUID
import kotlinx.serialization.encodeToString
import kotlinx.serialization.json.Json
import pl.kinora.BuildConfig

/** Profile i tokeny w prywatnej pamięci aplikacji (bez kopii zapasowej). Hasła nie są zapisywane. */
class ProfileStore(context: Context) {
    private val prefs = context.getSharedPreferences("kinora", Context.MODE_PRIVATE)

    fun all(): List<Profile> = runCatching {
        Json.decodeFromString<List<Profile>>(prefs.getString("profiles", "[]")!!)
    }.getOrDefault(emptyList())

    private fun write(list: List<Profile>) =
        prefs.edit().putString("profiles", Json.encodeToString(list)).apply()

    fun save(p: Profile) = write(all().filterNot { it.server == p.server && it.userId == p.userId } + p)

    /** Zmienia zapisany profil bez przestawiania kolejności. */
    fun update(p: Profile) = write(all().map { if (it.server == p.server && it.userId == p.userId) p else it })

    fun remove(p: Profile) = write(all().filterNot { it.server == p.server && it.userId == p.userId })

    private val installId: String = prefs.getString("installId", null)
        ?: UUID.randomUUID().toString().also { prefs.edit().putString("installId", it).apply() }

    /** Osobne id na użytkownika, żeby logowanie jednego profilu nie unieważniało innego. */
    fun device(userName: String) = Device(
        Build.MODEL ?: "Android",
        "$installId-${userName.lowercase().hashCode()}",
        BuildConfig.VERSION_NAME,
    )

    fun client(p: Profile) = Jellyfin(p.server, device(p.userName), p.token, p.userId)
}
