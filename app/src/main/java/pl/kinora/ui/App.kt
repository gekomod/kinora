package pl.kinora.ui

import android.app.Application
import android.os.SystemClock
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.activity.compose.BackHandler
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.background
import androidx.compose.foundation.gestures.BringIntoViewSpec
import androidx.compose.foundation.gestures.LocalBringIntoViewSpec
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Explore
import androidx.compose.material.icons.outlined.Settings
import androidx.compose.material.icons.outlined.VideoLibrary
import androidx.compose.material.icons.rounded.Home
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshots.Snapshot
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import pl.kinora.R
import pl.kinora.data.Filter
import pl.kinora.data.Sort
import pl.kinora.data.Jellyfin
import pl.kinora.data.Profile
import pl.kinora.data.ProfileStore
import pl.kinora.player.PlayerScreen

sealed interface Screen {
    data object Profiles : Screen
    data class Login(val server: String = "", val userName: String = "") : Screen
    data object Home : Screen
    data object Discover : Screen
    data object Libraries : Screen
    data object Favorites : Screen
    data object Settings : Screen
    data class Library(
        val id: String?,
        val name: String,
        val collectionType: String? = null,
        val sort: Sort = Sort.NAME,
        val filter: Filter = Filter.ALL,
    ) : Screen
    data class Detail(val id: String) : Screen
    data class Player(val itemId: String, val fromStart: Boolean) : Screen
    data class Trailer(val videoId: String) : Screen
}

class Navigator(private val stack: MutableList<Screen>) {
    val current get() = stack.last()
    val canGoBack get() = stack.size > 1
    val depth get() = stack.size
    fun open(s: Screen) { stack.add(s) }
    fun back() { if (stack.size > 1) stack.removeAt(stack.lastIndex) }
    /** Jednym krokiem, żeby rysowanie nie trafiło na pusty stos. */
    fun reset(vararg s: Screen) = Snapshot.withMutableSnapshot { stack.clear(); stack.addAll(s); Unit }
    fun tab(s: Screen) { if (s == Screen.Home) reset(Screen.Home) else reset(Screen.Home, s) }
}

/** Przewija tylko tyle, żeby element z fokusem był widoczny. */
@OptIn(ExperimentalFoundationApi::class)
private val MinimalScroll = object : BringIntoViewSpec {}

private const val LOCK_AFTER_MS = 5 * 60_000L

/** System może utworzyć aktywność od nowa; profil i otwarty ekran muszą to przetrwać (tylko w pamięci). */
class AppState(app: Application) : AndroidViewModel(app) {
    val store = ProfileStore(app)
    val nav = Navigator(mutableStateListOf(if (store.all().isEmpty()) Screen.Login() else Screen.Profiles))
    var profile by mutableStateOf<Profile?>(null)
    // Konto z odznaczonym „zapamiętaj mnie” żyje tylko do zamknięcia aplikacji.
    var session by mutableStateOf<Profile?>(null)
    // Bez tego profil z PIN-em blokowałby się zaraz po odtworzeniu aktywności.
    var leftAt = 0L
}

@OptIn(ExperimentalFoundationApi::class)
@Composable
fun KinoraApp(state: AppState) {
    val context = LocalContext.current
    val store = state.store
    val nav = state.nav
    var profile by state::profile
    var session by state::session
    val api: Jellyfin? = remember(profile?.server, profile?.token) { profile?.let(store::client) }
    val saved = rememberSaveableStateHolder()
    // Wczytane listy biblioteki, żeby po powrocie nie zaczynać od góry.
    val cache = remember(api) { LibraryCache() }

    val enter: (Profile) -> Unit = { profile = it; nav.reset(Screen.Home) }
    // Token wygasł: usuwamy profil i prosimy o hasło ponownie.
    val expired: () -> Unit = {
        profile?.let {
            store.remove(it)
            nav.reset(Screen.Login(it.server, it.userName))
        }
        profile = null
        session = null
    }

    // Profil z PIN-em po dłuższej przerwie wraca do ekranu wyboru, żeby dziecko go nie zastało otwartego.
    val lifecycle = LocalLifecycleOwner.current.lifecycle
    DisposableEffect(lifecycle) {
        val observer = LifecycleEventObserver { _, event ->
            if (event == Lifecycle.Event.ON_STOP) state.leftAt = SystemClock.elapsedRealtime()
            if (event == Lifecycle.Event.ON_START && profile?.pin != null && SystemClock.elapsedRealtime() - state.leftAt > LOCK_AFTER_MS) {
                profile = null
                nav.reset(Screen.Profiles)
            }
        }
        lifecycle.addObserver(observer)
        onDispose { lifecycle.removeObserver(observer) }
    }

    MaterialTheme(colorScheme = darkColorScheme(primary = Accent, onPrimary = Color.White, background = Night, surface = Panel)) {
        CompositionLocalProvider(LocalBringIntoViewSpec provides MinimalScroll) {
        Surface(color = Night, contentColor = Color.White, modifier = Modifier.fillMaxSize()) {
            BackHandler(enabled = nav.canGoBack) { nav.back() }
            val screen = nav.current
            saved.SaveableStateProvider("${nav.depth}:$screen") {
                when {
                    screen is Screen.Profiles -> ProfilesScreen(store, session, onPick = enter, onAdd = { nav.open(Screen.Login(it)) })
                    screen is Screen.Login -> LoginScreen(store, screen.server, screen.userName) { p, keep ->
                        if (keep) store.save(p) else session = p
                        // Po logowaniu wybór profilu.
                        profile = null
                        nav.reset(Screen.Profiles)
                    }
                    api == null -> Unit
                    screen is Screen.Player -> key(screen.itemId) {
                        PlayerScreen(api, screen.itemId, screen.fromStart, onExit = nav::back) { next ->
                            nav.back()
                            nav.open(Screen.Player(next, true))
                        }
                    }
                    screen is Screen.Trailer -> TrailerScreen(screen.videoId, onExit = nav::back)
                    screen is Screen.Detail -> DetailScreen(api, nav, screen.id, expired)
                    else -> Shell(screen, nav) {
                        when (screen) {
                            Screen.Home -> HomeScreen(api, nav, profile!!, expired)
                            Screen.Discover -> DiscoverScreen(api, nav, expired)
                            Screen.Libraries -> LibraryScreen(api, nav, profile!!, cache, null, expired)
                            Screen.Favorites -> FavoritesScreen(api, nav, expired)
                            Screen.Settings -> SettingsScreen(state, profile!!) { profile = it }
                            is Screen.Library -> LibraryScreen(api, nav, profile!!, cache, screen, expired)
                            else -> Unit
                        }
                    }
                }
            }
            LaunchedEffect(Unit) { AppUpdate.onStart(context) }
            // W czasie filmu okno czeka.
            if (screen !is Screen.Player && screen !is Screen.Trailer) AppUpdate.offered?.let { UpdateDialog(it) }
            Screensaver(api)
        }
        }
    }
}

private class Tab(val screen: Screen, val label: Int, val icon: ImageVector) {
    fun selected(current: Screen) = screen == current || (screen == Screen.Libraries && current is Screen.Library)
}

private val tabs = listOf(
    Tab(Screen.Home, R.string.start, Icons.Rounded.Home),
    Tab(Screen.Discover, R.string.discover, Icons.Outlined.Explore),
    Tab(Screen.Libraries, R.string.library, Icons.Outlined.VideoLibrary),
    Tab(Screen.Settings, R.string.settings, Icons.Outlined.Settings),
)

@Composable
private fun NavItem(tab: Tab, selected: Boolean, nav: Navigator, modifier: Modifier = Modifier) {
    Column(
        modifier.tvFocus().clip(Card)
            .clickable { nav.tab(tab.screen) }
            .padding(vertical = 8.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Icon(tab.icon, null, tint = if (selected) AccentLight else Muted)
        Text(stringResource(tab.label), fontSize = 11.sp, color = if (selected) Color.White else Muted, maxLines = 1)
        Box(Modifier.padding(top = 3.dp).size(22.dp, 2.dp).background(if (selected) AccentLight else Color.Transparent))
    }
}

/** Telefon w pionie ma menu na dole, TV i ekrany poziome po boku. */
@Composable
private fun Shell(screen: Screen, nav: Navigator, content: @Composable () -> Unit) {
    BoxWithConstraints(Modifier.fillMaxSize().background(Night)) {
        if (maxWidth > maxHeight) {
            Row(Modifier.fillMaxSize()) {
                Column(
                    Modifier.width(88.dp).fillMaxHeight().background(Color(0xFF0E171D)),
                    Arrangement.spacedBy(8.dp, Alignment.CenterVertically), Alignment.CenterHorizontally,
                ) {
                    LogoMark(Modifier.padding(bottom = 16.dp).size(34.dp, 28.dp))
                    tabs.forEach { NavItem(it, it.selected(screen), nav, Modifier.width(76.dp)) }
                }
                Box(Modifier.weight(1f).fillMaxHeight()) { content() }
            }
        } else {
            Column(Modifier.fillMaxSize()) {
                Box(Modifier.weight(1f).fillMaxWidth()) { content() }
                Row(
                    Modifier.fillMaxWidth().background(Color(0xFF0E171D)).navigationBarsPadding().padding(horizontal = 6.dp),
                    verticalAlignment = Alignment.CenterVertically,
                ) {
                    tabs.take(2).forEach { NavItem(it, it.selected(screen), nav, Modifier.weight(1f)) }
                    Box(
                        Modifier.padding(6.dp).tvFocus(CircleShape).size(56.dp).clip(CircleShape).background(Panel)
                            .clickable { nav.tab(Screen.Home) },
                        Alignment.Center,
                    ) { LogoMark(Modifier.size(28.dp, 24.dp)) }
                    tabs.drop(2).forEach { NavItem(it, it.selected(screen), nav, Modifier.weight(1f)) }
                }
            }
        }
    }
}
