package pl.kinora.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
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
import androidx.compose.material.icons.outlined.Theaters
import androidx.compose.material.icons.rounded.Add
import androidx.compose.material.icons.rounded.Check
import androidx.compose.material.icons.rounded.Favorite
import androidx.compose.material.icons.rounded.FavoriteBorder
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.Star
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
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
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import coil.compose.AsyncImage
import java.util.Locale
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.launch
import pl.kinora.R
import pl.kinora.data.Item
import pl.kinora.data.Jellyfin
import pl.kinora.data.TICKS_PER_SECOND
import pl.kinora.data.Trailers
import pl.kinora.data.badges
import pl.kinora.data.formatDuration
import pl.kinora.data.formatTime

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun DetailScreen(api: Jellyfin, nav: Navigator, id: String, onExpired: () -> Unit) {
    Load(id, { api.item(id) }, onExpired) { item ->
        var favorite by remember { mutableStateOf(item.userData?.favorite == true) }
        var tab by rememberSaveable { mutableIntStateOf(0) }
        val scope = rememberCoroutineScope()
        var trailer by remember { mutableStateOf<String?>(null) }
        val language = Locale.getDefault().language
        LaunchedEffect(item.id) { trailer = Trailers.find(item, language) }
        fun toggle() {
            val wanted = !favorite
            favorite = wanted
            scope.launch {
                try {
                    api.setFavorite(item.id, wanted)
                } catch (e: CancellationException) {
                    throw e
                } catch (e: Exception) {
                    favorite = !wanted
                }
            }
        }
        LazyColumn(Modifier.fillMaxSize().testTag("detail").navigationBarsPadding(), contentPadding = PaddingValues(bottom = 24.dp)) {
            item {
                Box(Modifier.fillMaxWidth().height(380.dp)) {
                    AsyncImage(api.backdrop(item) ?: api.poster(item), null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
                    Box(Modifier.fillMaxSize().background(Brush.verticalGradient(0f to Color(0x66000000), .4f to Color.Transparent, 1f to Night)))
                    Row(Modifier.fillMaxWidth().statusBarsPadding().padding(12.dp), Arrangement.SpaceBetween) {
                        RoundButton(Icons.AutoMirrored.Rounded.ArrowBack, stringResource(R.string.back)) { nav.back() }
                        RoundButton(
                            if (favorite) Icons.Rounded.Favorite else Icons.Rounded.FavoriteBorder,
                            stringResource(R.string.my_list), tint = if (favorite) AccentLight else Color.White,
                        ) { toggle() }
                    }
                    Column(Modifier.align(Alignment.BottomCenter).padding(horizontal = 24.dp), horizontalAlignment = Alignment.CenterHorizontally) {
                        val logo = api.logo(item)
                        if (logo != null) AsyncImage(logo, item.name, Modifier.height(110.dp).widthIn(max = 320.dp))
                        else Text(item.name, fontSize = 34.sp, fontWeight = FontWeight.Black, textAlign = TextAlign.Center)
                        if (item.type == "Episode") Text(item.label, color = Muted, textAlign = TextAlign.Center)
                    }
                }
            }
            item {
                Column(Modifier.fillMaxWidth().padding(20.dp, 10.dp), Arrangement.spacedBy(14.dp), Alignment.CenterHorizontally) {
                    FlowRow(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        item.badges().forEach {
                            Text(it, Modifier.border(1.dp, AccentLight, RoundedCornerShape(6.dp)).padding(10.dp, 4.dp), fontSize = 12.sp, fontWeight = FontWeight.Bold, color = AccentLight)
                        }
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) {
                        if (item.isPlayable) {
                            val resume = item.resumeTicks
                            val label = if (resume > 0) stringResource(R.string.resume_from, formatTime(resume / TICKS_PER_SECOND))
                            else stringResource(R.string.watch_now)
                            FocusButton(label, Modifier.widthIn(min = 220.dp).initialFocus(), icon = Icons.Rounded.PlayArrow) {
                                nav.open(Screen.Player(item.id, false))
                            }
                        }
                        RoundButton(if (favorite) Icons.Rounded.Check else Icons.Rounded.Add, stringResource(R.string.my_list), size = 48.dp) { toggle() }
                    }
                    trailer?.let { video ->
                        FocusButton(stringResource(R.string.trailer), primary = false, icon = Icons.Outlined.Theaters) {
                            nav.open(Screen.Trailer(video))
                        }
                    }
                    if (item.isPlayable && item.resumeTicks > 0) {
                        FocusButton(stringResource(R.string.from_start), primary = false) { nav.open(Screen.Player(item.id, true)) }
                    }
                    Row(horizontalArrangement = Arrangement.spacedBy(16.dp), verticalAlignment = Alignment.CenterVertically) {
                        item.year?.let { Text("$it") }
                        item.runTimeTicks?.let { Text(formatDuration(it)) }
                        item.officialRating?.let { Text(it) }
                        item.rating?.let {
                            Row(verticalAlignment = Alignment.CenterVertically) {
                                Icon(Icons.Rounded.Star, null, Modifier.size(18.dp), tint = Color(0xFFFFC83D))
                                Text(String.format(Locale.getDefault(), " %.1f", it))
                            }
                        }
                    }
                    Text(item.overview.orEmpty(), color = Color(0xFFDDE7EA), fontSize = 14.sp, lineHeight = 21.sp)
                }
            }
            if (item.type == "Series") item { Seasons(api, nav, item, onExpired) }
            item {
                Row(Modifier.fillMaxWidth().padding(horizontal = 12.dp), Arrangement.SpaceEvenly) {
                    listOf(R.string.about, R.string.cast, R.string.similar).forEachIndexed { i, title ->
                        Column(
                            Modifier.tvFocus().clip(Card).clickable { tab = i }.padding(16.dp, 10.dp),
                            horizontalAlignment = Alignment.CenterHorizontally,
                        ) {
                            Text(stringResource(title), fontWeight = if (tab == i) FontWeight.Bold else FontWeight.Normal, color = if (tab == i) Color.White else Muted)
                            Box(Modifier.padding(top = 6.dp).size(48.dp, 3.dp).background(if (tab == i) AccentLight else Color.Transparent))
                        }
                    }
                }
            }
            item {
                when (tab) {
                    0 -> Column(Modifier.padding(20.dp, 12.dp), Arrangement.spacedBy(10.dp)) {
                        Info(R.string.genre, item.genres.joinToString(", "))
                        Info(R.string.production, item.locations.joinToString(", "))
                        Info(R.string.quality, item.badges().joinToString(", "))
                    }
                    1 -> LazyRow(contentPadding = PaddingValues(16.dp, 12.dp), horizontalArrangement = Arrangement.spacedBy(14.dp)) {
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
                    else -> Box(Modifier.fillMaxWidth().heightIn(min = 200.dp, max = 240.dp)) {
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
private fun Info(label: Int, value: String) {
    if (value.isEmpty()) return
    Row {
        Text(stringResource(label), Modifier.width(100.dp), color = Muted, fontSize = 13.sp)
        Text(value, fontSize = 13.sp)
    }
}

@Composable
private fun Seasons(api: Jellyfin, nav: Navigator, series: Item, onExpired: () -> Unit) {
    Box(Modifier.fillMaxWidth().heightIn(min = 280.dp, max = 300.dp)) {
        Load(series.id, { api.seasons(series.id) }, onExpired) { seasons ->
            var selected by rememberSaveable { mutableStateOf<String?>(null) }
            val season = selected ?: seasons.firstOrNull()?.id ?: return@Load
            Column {
                LazyRow(contentPadding = PaddingValues(16.dp, 8.dp), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                    items(seasons) { s -> FocusButton(s.name, primary = s.id == season) { selected = s.id } }
                }
                Load(season, { api.episodes(series.id, season) }, onExpired) { episodes ->
                    LazyRow(contentPadding = PaddingValues(16.dp, 12.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                        items(episodes, key = { it.id }) { e -> PosterCard(api, e) { nav.open(Screen.Detail(e.id)) } }
                    }
                }
            }
        }
    }
}
