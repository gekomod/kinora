package pl.kinora.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.runtime.rememberCoroutineScope
import kotlinx.coroutines.launch
import androidx.compose.foundation.pager.HorizontalPager
import androidx.compose.foundation.pager.rememberPagerState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.outlined.Info
import androidx.compose.material.icons.outlined.Movie
import androidx.compose.material.icons.outlined.PlayCircle
import androidx.compose.material.icons.outlined.Star
import androidx.compose.material.icons.outlined.Tv
import androidx.compose.material.icons.outlined.VideoLibrary
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.Search
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.MutableState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import coil.compose.AsyncImage
import java.util.Calendar
import java.util.Locale
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import pl.kinora.R
import pl.kinora.data.Trailers
import pl.kinora.data.formatDuration
import pl.kinora.data.Filter
import pl.kinora.data.Sort
import pl.kinora.data.Item
import pl.kinora.data.Jellyfin
import pl.kinora.data.Profile

private class Shelf(val title: String, val items: List<Item>, val more: Screen? = null)
private class HomeData(
    val views: List<Item>,
    val recent: List<Item>,
    val featured: List<Item>,
    val resume: List<Item>,
    val shelves: List<Shelf>,
)

/** Przesuwany baner; sam przewija się co 6 s, o ile nie stoi na nim fokus pilota. */
@Composable
private fun Carousel(api: Jellyfin, items: List<Item>, nav: Navigator, greeted: MutableState<Boolean>, onFocus: () -> Unit) {
    val pager = rememberPagerState { items.size }
    // Fokus na start dostaje film, na którym karuzela stoi po wejściu, i tylko raz: potem mogłaby zabrać go z rzędu poniżej.
    val first = remember { pager.currentPage }
    var focused by remember { mutableStateOf(false) }
    val screen = LocalConfiguration.current.screenHeightDp
    val height = (screen * 0.56f).coerceIn(300f, 560f).dp
    LaunchedEffect(pager.settledPage, focused) {
        if (items.size > 1 && !focused) {
            delay(6_000)
            pager.animateScrollToPage((pager.currentPage + 1) % items.size)
        }
    }
    Box(Modifier.fillMaxWidth().height(height).testTag("carousel")) {
        HorizontalPager(pager, Modifier.fillMaxSize()) { page ->
            val item = items[page]
            val greet = page == first && !greeted.value
            LaunchedEffect(Unit) { if (greet) greeted.value = true }
            BoxWithConstraints(Modifier.fillMaxSize()) {
                // Na pionowym ekranie plakat wypełnia baner lepiej niż szerokie tło.
                val art = if (maxWidth < maxHeight) api.poster(item) ?: api.backdrop(item) else api.backdrop(item)
                AsyncImage(art, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
                Box(Modifier.fillMaxSize().background(Brush.verticalGradient(0f to Color(0x66000000), .35f to Color.Transparent, .7f to Night.copy(alpha = .75f), 1f to Night)))
                Column(Modifier.align(Alignment.BottomStart).padding(20.dp, 0.dp, 20.dp, 28.dp), Arrangement.spacedBy(10.dp)) {
                    if (item.year == Calendar.getInstance().get(Calendar.YEAR)) {
                        Text(stringResource(R.string.premiere), Modifier.clip(Pill).background(AccentBrush).padding(12.dp, 4.dp), fontSize = 11.sp, fontWeight = FontWeight.Bold)
                    }
                    val logo = api.logo(item)
                    if (logo != null) {
                        AsyncImage(logo, item.name, Modifier.height(90.dp).widthIn(max = 280.dp), alignment = Alignment.BottomStart)
                    } else {
                        Text(item.name, fontSize = 32.sp, lineHeight = 36.sp, fontWeight = FontWeight.Black, fontStyle = FontStyle.Italic, maxLines = 2, overflow = TextOverflow.Ellipsis)
                    }
                    val facts = item.genres.take(2) + listOfNotNull(
                        item.year?.toString(),
                        item.runTimeTicks?.takeIf { item.type != "Series" }?.let(::formatDuration),
                    )
                    Text(facts.joinToString("  •  "), fontSize = 13.sp, color = Muted)
                    var trailer by remember(item.id) { mutableStateOf<String?>(null) }
                    val language = Locale.getDefault().language
                    LaunchedEffect(item.id) { trailer = Trailers.find(item, language) }
                    Row(
                        Modifier.onFocusChanged {
                            focused = it.hasFocus
                            if (it.hasFocus) onFocus()
                        },
                        horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically,
                    ) {
                        FocusButton(stringResource(R.string.watch_now), Modifier.initialFocus(greet), icon = Icons.Rounded.PlayArrow) {
                            if (item.isPlayable) nav.open(Screen.Player(item.id, false)) else nav.open(Screen.Detail(item.id))
                        }
                        trailer?.let { video ->
                            FocusButton(stringResource(R.string.trailer), primary = false, icon = Icons.Outlined.PlayCircle) {
                                nav.open(Screen.Trailer(video))
                            }
                        }
                        RoundButton(Icons.Outlined.Info, stringResource(R.string.details)) { nav.open(Screen.Detail(item.id)) }
                    }
                }
            }
        }
        Row(Modifier.align(Alignment.BottomCenter).padding(10.dp), Arrangement.spacedBy(8.dp)) {
            repeat(items.size) {
                Box(Modifier.size(24.dp, 4.dp).clip(Pill).background(if (it == pager.currentPage) AccentLight else Color(0x55FFFFFF)))
            }
        }
    }
}

@Composable
private fun Category(label: String, icon: ImageVector, width: Dp, onClick: () -> Unit) {
    Column(
        Modifier.width(width).tvFocus().clip(Card).background(Color(0xB317242D)).border(1.dp, Line, Card)
            .clickable(onClick = onClick).padding(horizontal = 4.dp, vertical = 14.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Icon(icon, null, Modifier.size(28.dp), tint = AccentLight)
        Text(label, Modifier.padding(top = 8.dp), fontSize = 12.sp, maxLines = 1, overflow = TextOverflow.Ellipsis)
    }
}

@Composable
fun HomeScreen(api: Jellyfin, nav: Navigator, profile: Profile, onExpired: () -> Unit) {
    val nextTitle = stringResource(R.string.next_up)
    val forYou = stringResource(R.string.for_you)
    val latestTitle = stringResource(R.string.latest)
    Load(api, {
        coroutineScope {
            val views = api.views().filter { it.isVideoLibrary }
            val featured = async { api.featured() }
            val resume = async { api.resume() }
            val next = async { api.nextUp() }
            val suggested = async { api.suggestions() }
            val recent = async { api.latest() }
            val latest = views.map { v -> v to async { api.latest(v.id) } }
            val shelves = listOf(
                Shelf(nextTitle, next.await()),
                Shelf(forYou, suggested.await(), Screen.Library(null, "", sort = Sort.RATING)),
            ) + latest.map { (v, items) ->
                Shelf(latestTitle.format(v.name), items.await(), Screen.Library(v.id, v.name, v.collectionType, sort = Sort.ADDED))
            }
            HomeData(views, recent.await(), featured.await(), resume.await(), shelves.filter { it.items.isNotEmpty() })
        }
    }, onExpired) { data ->
        BoxWithConstraints(Modifier.fillMaxSize()) {
            // Telefon: 4 plakaty i 2 kafle „kontynuuj” w rzędzie. Szerokie ekrany mają stałe rozmiary.
            val phone = maxWidth < 600.dp
            val poster = if (phone) (maxWidth - 62.dp) / 4 else 132.dp
            val count = data.views.size + 1
            val category = ((maxWidth - 32.dp - 10.dp * (count - 1)) / count).coerceIn(68.dp, 120.dp)
            val list = rememberLazyListState()
            val greeted = remember { mutableStateOf(false) }
            val scope = rememberCoroutineScope()
            LazyColumn(Modifier.fillMaxSize().testTag("home"), list, contentPadding = PaddingValues(bottom = 24.dp)) {
                item {
                    Box {
                        if (data.featured.isNotEmpty()) Carousel(api, data.featured, nav, greeted) { scope.launch { list.animateScrollToItem(0) } }
                        else Box(Modifier.height(100.dp))
                        Row(Modifier.fillMaxWidth().statusBarsPadding().padding(16.dp, 8.dp), verticalAlignment = Alignment.CenterVertically) {
                            LogoMark(Modifier.size(34.dp, 28.dp))
                            Text("KINORA", Modifier.weight(1f).padding(start = 10.dp), fontSize = 20.sp, letterSpacing = 2.sp, fontWeight = FontWeight.Bold)
                            RoundButton(Icons.Rounded.Search, stringResource(R.string.search)) { nav.tab(Screen.Discover) }
                            Box(
                                Modifier.padding(start = 10.dp).tvFocus(CircleShape).size(42.dp).clip(CircleShape).background(AccentBrush)
                                    .clickable { nav.reset(Screen.Profiles) },
                                Alignment.Center,
                            ) {
                                Text(profile.userName.take(1).uppercase(), fontWeight = FontWeight.Bold)
                                AsyncImage(api.avatar(profile.userId, profile.imageTag), null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
                            }
                        }
                    }
                }
                item {
                    LazyRow(contentPadding = PaddingValues(16.dp, 4.dp), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        items(data.views) { v ->
                            val icon = when (v.collectionType) {
                                "movies" -> Icons.Outlined.Movie
                                "tvshows" -> Icons.Outlined.Tv
                                else -> Icons.Outlined.VideoLibrary
                            }
                            Category(v.name, icon, category) { nav.open(Screen.Library(v.id, v.name, v.collectionType)) }
                        }
                        item { Category(stringResource(R.string.my_list), Icons.Outlined.Star, category) { nav.open(Screen.Favorites) } }
                    }
                }
                if (data.recent.isNotEmpty()) item {
                    Column {
                        SectionTitle(stringResource(R.string.recently_added), moreLabel = R.string.see_all) {
                            nav.open(Screen.Library(null, "", sort = Sort.ADDED))
                        }
                        LazyRow(contentPadding = PaddingValues(16.dp, 10.dp), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                            items(data.recent, key = { it.id }) { item ->
                                Column(Modifier.width(poster), horizontalAlignment = Alignment.CenterHorizontally) {
                                    Tile(api, item, poster) { nav.open(Screen.Detail(item.id)) }
                                    Text(
                                        item.seriesName ?: item.name, Modifier.padding(top = 6.dp), fontSize = 11.sp, lineHeight = 15.sp,
                                        textAlign = TextAlign.Center, maxLines = 2, overflow = TextOverflow.Ellipsis,
                                    )
                                }
                            }
                        }
                    }
                }
                if (data.resume.isNotEmpty()) item {
                    val banner = if (data.resume.size == 1) maxWidth - 32.dp else (maxWidth - 56.dp).coerceAtMost(420.dp)
                    Column {
                        SectionTitle(stringResource(R.string.resume))
                        LazyRow(contentPadding = PaddingValues(16.dp, 10.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                            items(data.resume, key = { it.id }) { item ->
                                ResumeBanner(api, item, banner) { nav.open(Screen.Player(item.id, false)) }
                            }
                        }
                    }
                }
                items(data.shelves) { shelf ->
                    Column {
                        SectionTitle(shelf.title, more = shelf.more?.let { target -> { nav.open(target) } })
                        LazyRow(contentPadding = PaddingValues(16.dp, 10.dp), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                            items(shelf.items, key = { it.id }) { item -> Tile(api, item, poster) { nav.open(Screen.Detail(item.id)) } }
                        }
                    }
                }
            }
        }
    }
}
