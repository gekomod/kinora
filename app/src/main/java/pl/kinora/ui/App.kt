package pl.kinora.ui

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import pl.kinora.data.Jellyfin
import pl.kinora.data.Profile
import pl.kinora.data.ProfileStore
import pl.kinora.player.PlayerScreen

val Night = Color(0xFF0B1030)
val Deep = Color(0xFF1A2456)
val Accent = Color(0xFF4CC2FF)

sealed interface Screen {
    data object Profiles : Screen
    data class Login(val server: String = "", val userName: String = "") : Screen
    data object Home : Screen
    data class Library(val id: String, val name: String, val collectionType: String? = null) : Screen
    data class Detail(val id: String) : Screen
    data object Search : Screen
    data class Player(val itemId: String, val fromStart: Boolean) : Screen
}

class Navigator(private val stack: MutableList<Screen>) {
    val current get() = stack.last()
    val canGoBack get() = stack.size > 1
    val depth get() = stack.size
    fun open(s: Screen) { stack.add(s) }
    fun back() { if (stack.size > 1) stack.removeAt(stack.lastIndex) }
    fun reset(vararg s: Screen) { stack.clear(); stack.addAll(s) }
}

@Composable
fun KinoraApp() {
    val context = LocalContext.current
    val store = remember { ProfileStore(context.applicationContext) }
    val nav = remember { Navigator(mutableStateListOf<Screen>(Screen.Profiles)) }
    var profile by remember { mutableStateOf<Profile?>(null) }
    val api: Jellyfin? = remember(profile) { profile?.let(store::client) }
    val saved = rememberSaveableStateHolder()

    val enter: (Profile) -> Unit = { profile = it; nav.reset(Screen.Profiles, Screen.Home) }
    // Token wygasł: usuwamy profil i prosimy o hasło ponownie.
    val expired: () -> Unit = {
        profile?.let {
            store.remove(it)
            nav.reset(Screen.Profiles, Screen.Login(it.server, it.userName))
        }
        profile = null
    }

    MaterialTheme(colorScheme = darkColorScheme(primary = Accent, background = Night, surface = Night)) {
        Surface(color = Night, modifier = Modifier.fillMaxSize()) {
            BackHandler(enabled = nav.canGoBack) { nav.back() }
            val screen = nav.current
            if (screen is Screen.Player && api != null) {
                PlayerScreen(api, screen.itemId, screen.fromStart, onExit = nav::back)
            } else {
                Box(Modifier.fillMaxSize().background(Brush.verticalGradient(listOf(Deep, Night))).safeDrawingPadding()) {
                    saved.SaveableStateProvider("${nav.depth}:$screen") {
                        when (screen) {
                            Screen.Profiles -> ProfilesScreen(store, onPick = enter, onAdd = { nav.open(Screen.Login(it)) })
                            is Screen.Login -> LoginScreen(store, screen.server, screen.userName, onDone = enter)
                            else -> if (api != null) when (screen) {
                                Screen.Home -> HomeScreen(api, nav, expired)
                                is Screen.Library -> LibraryScreen(api, nav, screen, expired)
                                is Screen.Detail -> DetailScreen(api, nav, screen.id, expired)
                                Screen.Search -> SearchScreen(api, nav, expired)
                                else -> Unit
                            }
                        }
                    }
                }
            }
        }
    }
}

