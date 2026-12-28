package pl.kinora.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.IntrinsicSize
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.ArrowBack
import androidx.compose.material.icons.outlined.GraphicEq
import androidx.compose.material.icons.outlined.Hd
import androidx.compose.material.icons.outlined.Info
import androidx.compose.material.icons.outlined.Layers
import androidx.compose.material.icons.outlined.People
import androidx.compose.material.icons.outlined.PlayCircle
import androidx.compose.material.icons.rounded.Add
import androidx.compose.material.icons.rounded.Check
import androidx.compose.material.icons.rounded.Favorite
import androidx.compose.material.icons.rounded.FavoriteBorder
import androidx.compose.material.icons.rounded.KeyboardArrowDown
import androidx.compose.material.icons.rounded.MoreVert
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.Star
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.derivedStateOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import coil.compose.AsyncImage
import java.util.Locale
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.launch
import pl.kinora.R
import pl.kinora.data.Item
import pl.kinora.data.Jellyfin
import pl.kinora.data.TICKS_PER_SECOND
import pl.kinora.data.Trailers
import pl.kinora.data.ageLabel
import pl.kinora.data.badges
import pl.kinora.data.formatDuration
import pl.kinora.data.formatTime
import pl.kinora.data.watchedPercent

private class Title(val item: Item, val seasons: List<Item>, val next: Item?)

/** Zmiana na serwerze; przy błędzie cofamy to, co już pokazaliśmy. */
private fun CoroutineScope.send(undo: () -> Unit, request: suspend () -> Unit) = launch {
    try {
        request()
    } catch (e: CancellationException) {
        throw e
    } catch (e: Exception) {
        undo()
    }
}

@Composable
fun DetailScreen(api: Jellyfin, nav: Navigator, id: String, onExpired: () -> Unit) {
    Load(id, {
        coroutineScope {
            val item = api.item(id)
            if (item.type != "Series") Title(item, emptyList(), null)
            else {
                val seasons = async { api.seasons(item.id) }
                val next = async { api.nextEpisode(item.id) }
                Title(item, seasons.await(), next.await())
            }
        }
    }, onExpired) { Card(api, nav, it, onExpired) }
}

@Composable
private fun Card(api: Jellyfin, nav: Navigator, title: Title, onExpired: () -> Unit) {
    val item = title.item
    val series = item.type == "Series"
    val scope = rememberCoroutineScope()
    var favorite by remember { mutableStateOf(item.userData?.favorite == true) }
    var tab by rememberSaveable { mutableIntStateOf(0) }
    var trailer by remember { mutableStateOf<String?>(null) }
    val language = Locale.getDefault().language
    LaunchedEffect(item.id) { trailer = Trailers.find(item, language) }

    var seasonId by rememberSaveable { mutableStateOf(title.next?.seasonId ?: title.seasons.firstOrNull()?.id) }
    var episodes by remember { mutableStateOf<List<Item>?>(null) }
    var failed by remember { mutableStateOf(false) }
    var attempt by remember { mutableIntStateOf(0) }
    LaunchedEffect(seasonId, attempt) {
        val season = seasonId ?: return@LaunchedEffect
        episodes = null
        failed = false
        try {
            episodes = api.episodes(item.id, season)
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            failed = true
        }
    }

    // Co uruchomi „Oglądaj teraz” i który odcinek wyróżniamy. Stan pochodny,
    // żeby wiersze listy zawsze widziały aktualną wartość po wczytaniu odcinków.
    val current by remember {
        derivedStateOf {
            episodes?.let { list ->
                list.firstOrNull { it.id == title.next?.id } ?: list.firstOrNull { it.userData?.played != true } ?: list.firstOrNull()
            }
        }
    }
    val playable by remember { derivedStateOf { if (series) title.next ?: current else item.takeIf { it.isPlayable } } }
    val quality by remember { derivedStateOf { (if (series) current else item)?.badges().orEmpty() } }

    fun toggleFavorite() {
        val wanted = !favorite
        favorite = wanted
        scope.send({ favorite = !wanted }) { api.setFavorite(item.id, wanted) }
    }

    BoxWithConstraints(Modifier.fillMaxSize()) {
        val wide = maxWidth > maxHeight
        val hero = (LocalConfiguration.current.screenHeightDp * if (wide) 0.7f else 0.46f).coerceIn(260f, 520f).dp
        LazyColumn(Modifier.fillMaxSize().testTag("detail").navigationBarsPadding(), contentPadding = PaddingValues(bottom = 24.dp)) {
            item { Header(api, nav, item, hero, favorite, ::toggleFavorite) }
            item { Facts(item, title.seasons.size, quality) }
            item {
                Row(Modifier.padding(24.dp, 14.dp).widthIn(max = 560.dp).fillMaxWidth().height(IntrinsicSize.Min), Arrangement.spacedBy(10.dp)) {
                    val target = playable
                    if (target != null) {
                        val resume = target.resumeTicks
                        val label = if (resume > 0) stringResource(R.string.resume_from, formatTime(resume / TICKS_PER_SECOND))
                        else stringResource(R.string.watch_now)
                        Action(label, Icons.Rounded.PlayArrow, Modifier.weight(1.35f).initialFocus(), primary = true) {
                            nav.open(Screen.Player(target.id, false))
                        }
                    }
                    trailer?.let { video ->
                        Action(stringResource(R.string.trailer), Icons.Outlined.PlayCircle, Modifier.weight(1f)) { nav.open(Screen.Trailer(video)) }
                    }
                    Action(stringResource(R.string.my_list), if (favorite) Icons.Rounded.Check else Icons.Rounded.Add, Modifier.weight(1f)) { toggleFavorite() }
                }
            }
            if (item.isPlayable && item.resumeTicks > 0) item {
                FocusButton(stringResource(R.string.from_start), Modifier.padding(horizontal = 16.dp), primary = false) {
                    nav.open(Screen.Player(item.id, true))
                }
            }
            item { Text(item.overview.orEmpty(), Modifier.padding(16.dp, 4.dp), color = Color(0xFFDDE7EA), fontSize = 14.sp, lineHeight = 21.sp) }

            if (series && title.seasons.isNotEmpty()) {
                item { SeasonPicker(title.seasons, seasonId, episodes?.size) { seasonId = it } }
                val list = episodes
                if (list == null) item {
                    Box(Modifier.fillMaxWidth().height(100.dp), Alignment.Center) {
                        if (failed) FocusButton(stringResource(R.string.retry)) { attempt++ }
                        else CircularProgressIndicator(color = Accent)
                    }
                } else items(list, key = { it.id }) { episode ->
                    Episode(api, nav, episode, highlighted = episode.id == current?.id)
                }
            }

            item { Tabs(tab, series) { tab = it } }
            item {
                when (tab) {
                    0 -> About(item, quality)
                    1 -> Cast(api, item)
                    else -> Box(Modifier.fillMaxWidth().height(230.dp)) {
                        Load("similar", { api.similar(item.id) }, onExpired) { similar ->
                            LazyRow(contentPadding = PaddingValues(16.dp, 12.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                                items(similar) { s -> PosterCard(api, s) { nav.open(Screen.Detail(s.id)) } }
                            }
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun Header(api: Jellyfin, nav: Navigator, item: Item, height: androidx.compose.ui.unit.Dp, favorite: Boolean, onFavorite: () -> Unit) {
    Box(Modifier.fillMaxWidth().height(height)) {
        AsyncImage(api.backdrop(item) ?: api.poster(item), null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
        Box(Modifier.fillMaxSize().background(Brush.verticalGradient(0f to Color(0x77000000), .35f to Color.Transparent, .65f to Color.Transparent, 1f to Night)))
        Row(Modifier.fillMaxWidth().statusBarsPadding().padding(12.dp), verticalAlignment = Alignment.CenterVertically) {
            RoundButton(Icons.AutoMirrored.Rounded.ArrowBack, stringResource(R.string.back)) { nav.back() }
            LogoMark(Modifier.padding(start = 12.dp).size(28.dp, 23.dp))
            Text("KINORA", Modifier.weight(1f).padding(start = 8.dp), fontSize = 17.sp, letterSpacing = 2.sp, fontWeight = FontWeight.Bold)
            RoundButton(
                if (favorite) Icons.Rounded.Favorite else Icons.Rounded.FavoriteBorder,
                stringResource(R.string.my_list), tint = if (favorite) AccentLight else Color.White, onClick = onFavorite,
            )
        }
        Column(Modifier.align(Alignment.BottomStart).padding(horizontal = 16.dp), Arrangement.spacedBy(8.dp)) {
            val kind = when (item.type) {
                "Series" -> R.string.kind_series
                "Episode" -> R.string.kind_episode
                else -> R.string.kind_movie
            }
            Text(stringResource(kind), Modifier.clip(Pill).background(AccentBrush).padding(14.dp, 4.dp), fontSize = 11.sp, fontWeight = FontWeight.Bold)
            val logo = api.logo(item)
            if (logo != null) AsyncImage(logo, item.name, Modifier.height(100.dp).widthIn(max = 280.dp), alignment = Alignment.BottomStart)
            else Text(item.name, fontSize = 32.sp, lineHeight = 36.sp, fontWeight = FontWeight.Black)
            if (item.type == "Episode") Text(item.label, color = Muted)
        }
    }
}

@Composable
private fun Badge(text: String, color: Color) {
    Text(text, Modifier.border(1.dp, color, RoundedCornerShape(7.dp)).padding(8.dp, 2.dp), color = color, fontSize = 11.sp, fontWeight = FontWeight.Bold)
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun Facts(item: Item, seasons: Int, quality: List<String>) {
    val facts = listOfNotNull(
        item.year?.toString(),
        if (item.type == "Series") stringResource(R.string.season_count, seasons) else item.runTimeTicks?.let(::formatDuration),
    ) + item.genres.take(2)
    FlowRow(Modifier.fillMaxWidth().padding(16.dp, 12.dp, 16.dp, 0.dp), Arrangement.spacedBy(8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Text(facts.joinToString("  •  "), Modifier.padding(end = 8.dp), fontSize = 13.sp)
        ageLabel(item.officialRating)?.let { Badge(it, Color.White) }
        quality.forEach { Badge(it, if (it.contains("UHD")) Color(0xFFFFC83D) else AccentLight) }
    }
}

@Composable
private fun Action(label: String, icon: ImageVector, modifier: Modifier, primary: Boolean = false, onClick: () -> Unit) {
    Row(
        modifier.fillMaxHeight().tvFocus(Pill).clip(Pill)
            .then(if (primary) Modifier.background(AccentBrush) else Modifier.background(Color(0x9917242D)))
            .border(1.dp, if (primary) AccentLight else Line, Pill)
            .clickable(onClick = onClick).padding(horizontal = 8.dp, vertical = 14.dp),
        Arrangement.Center, Alignment.CenterVertically,
    ) {
        Icon(icon, null, Modifier.padding(end = 6.dp).size(20.dp))
        Text(label, fontSize = 13.sp, fontWeight = FontWeight.SemiBold, maxLines = 2, textAlign = TextAlign.Center)
    }
}

@Composable
private fun SeasonPicker(seasons: List<Item>, selected: String?, count: Int?, onSelect: (String) -> Unit) {
    var open by remember { mutableStateOf(false) }
    Row(Modifier.fillMaxWidth().padding(16.dp, 14.dp, 16.dp, 8.dp), Arrangement.SpaceBetween, Alignment.CenterVertically) {
        Box {
            FocusButton(
                seasons.firstOrNull { it.id == selected }?.name ?: stringResource(R.string.season),
                icon = Icons.Rounded.KeyboardArrowDown,
            ) { open = true }
            DropdownMenu(open, { open = false }, Modifier.noKeyboard()) {
                seasons.forEach { s -> DropdownMenuItem({ Text(s.name) }, onClick = { open = false; onSelect(s.id) }) }
            }
        }
        if (count != null) Text(stringResource(R.string.episode_count, count), color = Muted, fontSize = 13.sp)
    }
}

/** Wiersz odcinka; ten do obejrzenia jest większy i ma opis. */
@Composable
private fun Episode(api: Jellyfin, nav: Navigator, episode: Item, highlighted: Boolean) {
    val scope = rememberCoroutineScope()
    var played by remember(episode) { mutableStateOf(episode.userData?.played == true) }
    var menu by remember { mutableStateOf(false) }
    val name = listOfNotNull(episode.episode?.let { "$it." }, episode.name).joinToString(" ")
    Row(
        Modifier.fillMaxWidth().padding(12.dp, 4.dp).tvFocus().clip(Card)
            .background(if (highlighted) Color(0xFF15303A) else Color(0x8017242D))
            .border(1.dp, if (highlighted) AccentLight else Line, Card)
            .clickable { nav.open(Screen.Player(episode.id, false)) }
            .padding(8.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Box(Modifier.width(if (highlighted) 140.dp else 108.dp).aspectRatio(if (highlighted) 1.6f else 16f / 9f).clip(RoundedCornerShape(10.dp)).background(Panel), Alignment.Center) {
            AsyncImage(api.poster(episode), null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
            if (highlighted) {
                Box(Modifier.size(40.dp).border(1.5.dp, Color.White, CircleShape).clip(CircleShape).background(Color(0x66000000)), Alignment.Center) {
                    Icon(Icons.Rounded.PlayArrow, null)
                }
            }
            episode.watchedPercent()?.let { percent ->
                Box(Modifier.align(Alignment.BottomStart).padding(6.dp).fillMaxWidth().height(4.dp).clip(Pill).background(Color(0x99FFFFFF))) {
                    Box(Modifier.fillMaxWidth(percent / 100f).height(4.dp).background(Accent))
                }
            }
        }
        Column(Modifier.weight(1f).padding(horizontal = 12.dp), Arrangement.spacedBy(3.dp)) {
            Text(name, fontWeight = FontWeight.SemiBold, fontSize = 14.sp, maxLines = 2, overflow = TextOverflow.Ellipsis)
            Row(verticalAlignment = Alignment.CenterVertically) {
                episode.runTimeTicks?.let { Text(formatDuration(it), color = Muted, fontSize = 12.sp) }
                if (played) Icon(Icons.Rounded.Check, stringResource(R.string.watched), Modifier.padding(start = 6.dp).size(16.dp), tint = AccentLight)
            }
            if (highlighted) Text(episode.overview.orEmpty(), color = Muted, fontSize = 12.sp, lineHeight = 17.sp, maxLines = 4, overflow = TextOverflow.Ellipsis)
        }
        Box {
            RoundButton(Icons.Rounded.MoreVert, stringResource(R.string.options), size = 36.dp) { menu = true }
            DropdownMenu(menu, { menu = false }, Modifier.noKeyboard()) {
                DropdownMenuItem({ Text(stringResource(R.string.details)) }, onClick = { menu = false; nav.open(Screen.Detail(episode.id)) })
                DropdownMenuItem({ Text(stringResource(R.string.from_start)) }, onClick = { menu = false; nav.open(Screen.Player(episode.id, true)) })
                DropdownMenuItem(
                    { Text(stringResource(if (played) R.string.mark_unwatched else R.string.mark_watched)) },
                    onClick = {
                        menu = false
                        val wanted = !played
                        played = wanted
                        scope.send({ played = !wanted }) { api.setPlayed(episode.id, wanted) }
                    },
                )
            }
        }
    }
}

@Composable
private fun Tabs(selected: Int, series: Boolean, onSelect: (Int) -> Unit) {
    val tabs = listOf(
        (if (series) R.string.about_series else R.string.about) to Icons.Outlined.Info,
        R.string.cast to Icons.Outlined.People,
        R.string.similar to Icons.Outlined.Layers,
    )
    Row(Modifier.fillMaxWidth().padding(12.dp, 12.dp, 12.dp, 0.dp)) {
        tabs.forEachIndexed { i, (label, icon) ->
            val on = selected == i
            Column(Modifier.weight(1f).tvFocus().clip(Card).clickable { onSelect(i) }.padding(top = 10.dp), horizontalAlignment = Alignment.CenterHorizontally) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Icon(icon, null, Modifier.padding(end = 6.dp).size(18.dp), tint = if (on) Color.White else Muted)
                    Text(stringResource(label), fontSize = 13.sp, fontWeight = if (on) FontWeight.Bold else FontWeight.Normal, color = if (on) Color.White else Muted)
                }
                Box(Modifier.padding(top = 8.dp).fillMaxWidth().height(2.dp).background(if (on) AccentLight else Line))
            }
        }
    }
}

@Composable
private fun Stat(icon: ImageVector, value: String, label: String, modifier: Modifier, tint: Color = AccentLight) {
    Column(
        modifier.fillMaxHeight().clip(Card).background(Color(0x9917242D)).border(1.dp, Line, Card).padding(8.dp, 14.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        Icon(icon, null, Modifier.size(28.dp), tint = tint)
        Text(value, Modifier.padding(top = 6.dp), fontWeight = FontWeight.Bold, textAlign = TextAlign.Center, fontSize = 14.sp)
        Text(label, fontSize = 11.sp, color = Muted, textAlign = TextAlign.Center)
    }
}

/** Kafle tylko dla tego, co serwer faktycznie wie o tytule. */
@Composable
private fun About(item: Item, quality: List<String>) {
    val atmos = "Dolby Atmos" in quality
    val picture = quality.filter { it != "Dolby Atmos" }
    Column(Modifier.padding(16.dp, 14.dp), Arrangement.spacedBy(12.dp)) {
        Row(Modifier.fillMaxWidth().height(IntrinsicSize.Min), Arrangement.spacedBy(10.dp)) {
            item.rating?.let {
                Stat(Icons.Rounded.Star, String.format(Locale.getDefault(), "%.1f", it), stringResource(R.string.user_rating), Modifier.weight(1f), Color(0xFFFFC83D))
            }
            if (picture.isNotEmpty()) Stat(Icons.Outlined.Hd, picture.joinToString(" · "), stringResource(R.string.picture), Modifier.weight(1f))
            if (atmos) Stat(Icons.Outlined.GraphicEq, "Dolby Atmos", stringResource(R.string.sound), Modifier.weight(1f))
        }
        if (item.genres.isNotEmpty()) Line(R.string.genre, item.genres.joinToString(", "))
        if (item.locations.isNotEmpty()) Line(R.string.production, item.locations.joinToString(", "))
    }
}

@Composable
private fun Line(label: Int, value: String) {
    Row {
        Text(stringResource(label), Modifier.width(100.dp), color = Muted, fontSize = 13.sp)
        Text(value, fontSize = 13.sp)
    }
}

@Composable
private fun Cast(api: Jellyfin, item: Item) {
    LazyRow(contentPadding = PaddingValues(16.dp, 12.dp), horizontalArrangement = Arrangement.spacedBy(14.dp)) {
        items(item.people.take(20)) { p ->
            Column(Modifier.width(88.dp).tvFocus(), horizontalAlignment = Alignment.CenterHorizontally) {
                Box(Modifier.size(80.dp).clip(CircleShape).background(Panel), Alignment.Center) {
                    Text(p.name.take(1), fontSize = 26.sp)
                    if (p.imageTag != null) AsyncImage(api.imageUrl(p.id, "Primary", 200), null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
                }
                Text(p.name, fontSize = 12.sp, textAlign = TextAlign.Center, maxLines = 2)
                Text(p.role.orEmpty(), fontSize = 11.sp, color = Muted, textAlign = TextAlign.Center, maxLines = 1)
            }
        }
    }
}
