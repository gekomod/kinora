package pl.kinora.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.GridItemSpan
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.itemsIndexed
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.ViewList
import androidx.compose.material.icons.outlined.Folder
import androidx.compose.material.icons.outlined.GridView
import androidx.compose.material.icons.outlined.Movie
import androidx.compose.material.icons.outlined.Tune
import androidx.compose.material.icons.outlined.Tv
import androidx.compose.material.icons.rounded.Check
import androidx.compose.material.icons.rounded.KeyboardArrowDown
import androidx.compose.material.icons.rounded.Search
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.Icon
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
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
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.layout.layout
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import coil.compose.AsyncImage
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import pl.kinora.R
import pl.kinora.data.Filter
import pl.kinora.data.HttpError
import pl.kinora.data.Item
import pl.kinora.data.ItemList
import pl.kinora.data.Jellyfin
import pl.kinora.data.Profile
import pl.kinora.data.Sort
import pl.kinora.data.ageLabel
import pl.kinora.data.formatDuration
import pl.kinora.data.watchedPercent

/** Rozszerza element o marginesy siatki po obu stronach. */
private fun Modifier.bleed(by: Dp) = layout { measurable, constraints ->
    val width = constraints.maxWidth + by.roundToPx() * 2
    val placeable = measurable.measure(constraints.copy(minWidth = width, maxWidth = width))
    layout(constraints.maxWidth, placeable.height) { placeable.place(-by.roundToPx(), 0) }
}

class LibraryCache {
    val lists = mutableMapOf<String, ItemList>()
}

private class Shelves(val views: List<Item>, val counts: Map<String, Int>, val total: Int)

private val sortNames = mapOf(Sort.NAME to R.string.sort_name, Sort.ADDED to R.string.sort_added, Sort.YEAR to R.string.sort_year, Sort.RATING to R.string.sort_rating)
private val filterNames = mapOf(Filter.ALL to R.string.all, Filter.UNWATCHED to R.string.unwatched, Filter.STARTED to R.string.started, Filter.FAVORITE to R.string.favorites)

@Composable
private fun Chip(label: String, icon: ImageVector?, selected: Boolean, modifier: Modifier = Modifier, onClick: () -> Unit) {
    Row(
        modifier.tvFocus(Pill).clip(Pill)
            .then(if (selected) Modifier.background(AccentBrush) else Modifier.background(Color(0x9917242D)))
            .border(1.dp, if (selected) AccentLight else Line, Pill)
            .clickable(onClick = onClick).height(40.dp).padding(horizontal = 14.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        if (icon != null) Icon(icon, null, Modifier.padding(end = 6.dp).size(18.dp), tint = Color.White)
        Text(label, fontSize = 13.sp, maxLines = 1)
    }
}

@Composable
private fun <T> Choice(options: Map<T, Int>, selected: T, onSelect: (T) -> Unit, anchor: @Composable (open: () -> Unit) -> Unit) {
    var open by remember { mutableStateOf(false) }
    Box {
        anchor { open = true }
        DropdownMenu(open, { open = false }, Modifier.noKeyboard()) {
            options.forEach { (value, name) ->
                DropdownMenuItem(
                    text = { Text(stringResource(name)) },
                    onClick = { open = false; onSelect(value) },
                    trailingIcon = if (value == selected) ({ Icon(Icons.Rounded.Check, null) }) else null,
                )
            }
        }
    }
}

@Composable
private fun AgeBadge(rating: String?) {
    val label = ageLabel(rating) ?: return
    val green = Color(0xFF7ED992)
    Text(label, Modifier.border(1.dp, green, RoundedCornerShape(6.dp)).padding(6.dp, 1.dp), color = green, fontSize = 11.sp, fontWeight = FontWeight.Bold)
}

@Composable
private fun Art(api: Jellyfin, item: Item, modifier: Modifier) {
    Box(modifier.clip(Card).background(Panel).border(1.dp, Line, Card)) {
        Text(item.name, Modifier.align(Alignment.Center).padding(6.dp), textAlign = TextAlign.Center, fontSize = 12.sp)
        AsyncImage(api.poster(item), item.name, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
        if (item.userData?.played == true) {
            Box(Modifier.align(Alignment.TopEnd).padding(6.dp).size(24.dp).clip(CircleShape).background(AccentBrush), Alignment.Center) {
                Icon(Icons.Rounded.Check, stringResource(R.string.watched), Modifier.size(16.dp))
            }
        }
        NewBadge(item, Modifier.align(Alignment.TopStart).padding(start = 6.dp))
        item.watchedPercent()?.let { percent ->
            Row(
                Modifier.align(Alignment.BottomStart).fillMaxWidth().background(Color(0xAA000000)).padding(8.dp, 5.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Box(Modifier.weight(1f).height(4.dp).clip(Pill).background(Color(0x66FFFFFF))) {
                    Box(Modifier.fillMaxWidth(percent / 100f).height(4.dp).background(AccentLight))
                }
                Text("$percent%", Modifier.padding(start = 6.dp), fontSize = 10.sp)
            }
        }
    }
}

private fun details(item: Item): String =
    listOfNotNull(item.year?.toString(), item.runTimeTicks?.takeIf { item.type != "Series" }?.let(::formatDuration)).joinToString(" • ")

@Composable
private fun GridCard(api: Jellyfin, item: Item, modifier: Modifier, onClick: () -> Unit) {
    Column(modifier) {
        Art(api, item, Modifier.fillMaxWidth().aspectRatio(2f / 3f).tvFocus().clickable(onClick = onClick))
        Text(item.name, Modifier.padding(top = 6.dp), maxLines = 2, minLines = 2, overflow = TextOverflow.Ellipsis, fontSize = 13.sp, lineHeight = 17.sp, fontWeight = FontWeight.SemiBold)
        Text(details(item), fontSize = 11.sp, color = Muted, maxLines = 1)
        Box(Modifier.padding(top = 4.dp).height(20.dp)) { AgeBadge(item.officialRating) }
    }
}

@Composable
private fun ListCard(api: Jellyfin, item: Item, modifier: Modifier, onClick: () -> Unit) {
    Row(
        modifier.fillMaxWidth().tvFocus().clip(Card).background(Color(0x9917242D)).clickable(onClick = onClick).padding(8.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Art(api, item, Modifier.width(64.dp).aspectRatio(2f / 3f))
        Column(Modifier.weight(1f).padding(horizontal = 12.dp)) {
            Text(item.name, maxLines = 2, overflow = TextOverflow.Ellipsis, fontWeight = FontWeight.SemiBold)
            Text(details(item), fontSize = 12.sp, color = Muted)
        }
        AgeBadge(item.officialRating)
    }
}

/** Biblioteka: wszystkie tytuły albo jedna biblioteka lub kolekcja. */
@Composable
fun LibraryScreen(api: Jellyfin, nav: Navigator, profile: Profile, cache: LibraryCache, screen: Screen.Library?, onExpired: () -> Unit) {
    Load(api, {
        val views = api.views().filter { it.isVideoLibrary }
        val counts = views.associate { it.id to api.browse(it.id, it.collectionType, limit = 1).total }
        Shelves(views, counts, api.browse(null, null, limit = 1).total)
    }, onExpired) { shelves ->
        var selected by rememberSaveable { mutableStateOf(screen?.id) }
        var sort by rememberSaveable { mutableStateOf(screen?.sort ?: Sort.NAME) }
        var filter by rememberSaveable { mutableStateOf(screen?.filter ?: Filter.ALL) }
        var query by rememberSaveable { mutableStateOf("") }
        var asList by rememberSaveable { mutableStateOf(false) }
        var term by remember { mutableStateOf(query) }
        LaunchedEffect(query) { delay(400); term = query }

        val view = shelves.views.firstOrNull { it.id == selected }
        // Kolekcja lub folder spoza listy bibliotek zachowuje swój typ i nazwę.
        val type = view?.collectionType ?: screen?.takeIf { it.id == selected }?.collectionType
        val key = listOf(selected, sort, filter, term.trim()).joinToString("|")
        var list by remember(key) { mutableStateOf(cache.lists[key]) }
        var failed by remember(key) { mutableStateOf(false) }
        var loading by remember(key) { mutableStateOf(false) }
        var attempt by remember { mutableIntStateOf(0) }
        val scope = rememberCoroutineScope()

        suspend fun fetch(start: Int, limit: Int) {
            loading = true
            try {
                val page = api.browse(selected, type, start, limit, sort, filter, term)
                val items = if (start == 0) page.items else (list?.items.orEmpty() + page.items).distinctBy { it.id }
                val result = ItemList(items, page.total)
                cache.lists[key] = result
                list = result
                failed = false
            } catch (e: CancellationException) {
                throw e
            } catch (e: HttpError) {
                if (e.code == 401) onExpired() else failed = true
            } catch (e: Exception) {
                failed = true
            }
            loading = false
        }
        // Po powrocie odświeżamy tyle pozycji, ile było wczytanych.
        LaunchedEffect(key, attempt) { fetch(0, (list?.items?.size ?: 0).coerceAtLeast(60)) }

        LazyVerticalGrid(
            if (asList) GridCells.Adaptive(320.dp) else GridCells.Adaptive(104.dp),
            Modifier.fillMaxSize().testTag("library"),
            contentPadding = PaddingValues(start = 16.dp, end = 16.dp, bottom = 24.dp),
            horizontalArrangement = Arrangement.spacedBy(12.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            val full: (androidx.compose.foundation.lazy.grid.LazyGridItemSpanScope.() -> GridItemSpan) = { GridItemSpan(maxLineSpan) }
            item(span = full) {
                Box(Modifier.bleed(16.dp).clipToBounds()) {
                    Aurora(Modifier.matchParentSize())
                    Box(Modifier.matchParentSize().background(Brush.verticalGradient(listOf(Color.Transparent, Night))))
                    Column(Modifier.statusBarsPadding().padding(16.dp, 8.dp)) {
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            LogoMark(Modifier.size(34.dp, 28.dp))
                            Text("KINORA", Modifier.weight(1f).padding(start = 10.dp), fontSize = 20.sp, letterSpacing = 2.sp, fontWeight = FontWeight.Bold)
                            RoundButton(Icons.Rounded.Search, stringResource(R.string.discover)) { nav.tab(Screen.Discover) }
                            Box(
                                Modifier.padding(start = 10.dp).tvFocus(CircleShape).size(42.dp).clip(CircleShape).background(AccentBrush)
                                    .clickable { nav.reset(Screen.Profiles) },
                                Alignment.Center,
                            ) {
                                Text(profile.userName.take(1).uppercase(), fontWeight = FontWeight.Bold)
                                AsyncImage(api.avatar(profile.userId, profile.imageTag), null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
                            }
                        }
                        val title = view?.name ?: screen?.takeIf { it.id == selected }?.name ?: stringResource(R.string.library)
                        Text(title, Modifier.padding(top = 18.dp), fontSize = 32.sp, fontWeight = FontWeight.Bold)
                        val counts = listOf("${shelves.total} " + stringResource(R.string.titles)) +
                            shelves.views.map { "${it.name} ${shelves.counts[it.id] ?: 0}" }
                        Text(counts.joinToString("  •  "), fontSize = 12.sp, color = Muted)
                    }
                }
            }
            item(span = full) {
                Row(horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically) {
                    OutlinedTextField(
                        query, { query = it }, Modifier.keyboardOnlyHere().weight(1f).height(54.dp),
                        placeholder = { Text(stringResource(R.string.search_library), color = Muted, maxLines = 1) },
                        leadingIcon = { Icon(Icons.Rounded.Search, null, tint = Muted) },
                        singleLine = true, shape = Card,
                        colors = OutlinedTextFieldDefaults.colors(unfocusedBorderColor = Line, unfocusedContainerColor = Color(0x99111C23)),
                    )
                    Choice(filterNames, filter, { filter = it }) { open ->
                        RoundButton(
                            Icons.Outlined.Tune, stringResource(R.string.filters), size = 52.dp,
                            tint = if (filter == Filter.ALL) Color.White else AccentLight, onClick = open,
                        )
                    }
                }
            }
            item(span = full) {
                LazyRow(contentPadding = PaddingValues(vertical = 4.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    item { Chip(stringResource(R.string.all), Icons.Outlined.GridView, selected == null, Modifier.initialFocus(selected == null)) { selected = null } }
                    items(shelves.views) { v ->
                        val icon = when (v.collectionType) {
                            "movies" -> Icons.Outlined.Movie
                            "tvshows" -> Icons.Outlined.Tv
                            else -> Icons.Outlined.Folder
                        }
                        Chip(v.name, icon, selected == v.id, Modifier.initialFocus(selected == v.id)) { selected = v.id }
                    }
                }
            }
            item(span = full) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Choice(sortNames, sort, { sort = it }) { open ->
                        Chip(stringResource(R.string.sort, stringResource(sortNames.getValue(sort))), Icons.Rounded.KeyboardArrowDown, false, onClick = open)
                    }
                    if (filter != Filter.ALL) Text(stringResource(filterNames.getValue(filter)), Modifier.padding(start = 10.dp), color = AccentLight, fontSize = 12.sp)
                    Spacer(Modifier.weight(1f))
                    RoundButton(Icons.Outlined.GridView, stringResource(R.string.grid_view), size = 40.dp, tint = if (asList) Muted else AccentLight) { asList = false }
                    Spacer(Modifier.width(8.dp))
                    RoundButton(Icons.AutoMirrored.Rounded.ViewList, stringResource(R.string.list_view), size = 40.dp, tint = if (asList) AccentLight else Muted) { asList = true }
                }
            }
            val items = list?.items.orEmpty()
            itemsIndexed(items, key = { _, it -> it.id }) { index, item ->
                val open = { nav.open(if (item.isFolder) Screen.Library(item.id, item.name) else Screen.Detail(item.id)) }
                if (asList) ListCard(api, item, Modifier, open) else GridCard(api, item, Modifier, open)
                if (index >= items.size - 12 && !loading && !failed && items.size < (list?.total ?: 0)) {
                    LaunchedEffect(key, items.size) { scope.launch { fetch(items.size, 60) } }
                }
            }
            item(span = full) {
                Column(Modifier.fillMaxWidth().padding(12.dp), horizontalAlignment = Alignment.CenterHorizontally) {
                    when {
                        failed -> {
                            Text(stringResource(R.string.error_network))
                            FocusButton(stringResource(R.string.retry), Modifier.padding(8.dp)) { failed = false; attempt++ }
                        }
                        loading -> CircularProgressIndicator(color = Accent)
                        list != null && items.isEmpty() -> Text(stringResource(R.string.empty), color = Muted)
                    }
                }
            }
        }
    }
}
