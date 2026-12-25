package pl.kinora.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.GridItemSpan
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.itemsIndexed
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import coil.compose.AsyncImage
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import pl.kinora.R
import pl.kinora.data.Item
import pl.kinora.data.Jellyfin

private class Shelf(val title: String, val items: List<Item>)
private class HomeData(val views: List<Item>, val shelves: List<Shelf>)

/** Duży baner z tłem i logo; bez logo pokazuje tytuł tekstem. */
@Composable
fun Hero(api: Jellyfin, item: Item, content: @Composable () -> Unit) {
    Box(Modifier.fillMaxWidth().height(360.dp)) {
        AsyncImage(api.backdrop(item), null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
        Box(Modifier.fillMaxSize().background(Brush.verticalGradient(listOf(Color.Transparent, Night.copy(alpha = .55f), Night))))
        Column(Modifier.align(Alignment.BottomStart).padding(24.dp).widthIn(max = 520.dp), Arrangement.spacedBy(10.dp)) {
            val logo = api.logo(item)
            if (logo != null) {
                AsyncImage(logo, item.name, Modifier.height(96.dp).widthIn(max = 320.dp), alignment = Alignment.BottomStart)
            } else {
                Text(item.seriesName ?: item.name, style = MaterialTheme.typography.headlineLarge)
            }
            content()
        }
    }
}

@Composable
private fun ShelfRow(api: Jellyfin, shelf: Shelf, nav: Navigator) {
    Column {
        Text(shelf.title, Modifier.padding(start = 24.dp, top = 12.dp), style = MaterialTheme.typography.titleLarge)
        LazyRow(contentPadding = PaddingValues(24.dp, 12.dp), horizontalArrangement = Arrangement.spacedBy(16.dp)) {
            itemsIndexed(shelf.items, key = { _, it -> it.id }) { _, item ->
                PosterCard(api, item) { nav.open(Screen.Detail(item.id)) }
            }
        }
    }
}

@Composable
fun HomeScreen(api: Jellyfin, nav: Navigator, onExpired: () -> Unit) {
    val resumeTitle = stringResource(R.string.resume)
    val nextTitle = stringResource(R.string.next_up)
    val latestTitle = stringResource(R.string.latest)
    Load(api, {
        coroutineScope {
            val views = api.views().filter { it.isVideoLibrary }
            val resume = async { api.resume() }
            val next = async { api.nextUp() }
            val latest = views.map { v -> v to async { api.latest(v.id) } }
            val shelves = listOf(Shelf(resumeTitle, resume.await()), Shelf(nextTitle, next.await())) +
                latest.map { (v, items) -> Shelf(latestTitle.format(v.name), items.await()) }
            HomeData(views, shelves.filter { it.items.isNotEmpty() })
        }
    }, onExpired) { data ->
        val featured = data.shelves.firstNotNullOfOrNull { s -> s.items.firstOrNull { api.backdrop(it) != null } }
        LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(bottom = 32.dp)) {
            item {
                LazyRow(contentPadding = PaddingValues(24.dp, 12.dp), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                    item { FocusButton(stringResource(R.string.search), primary = false) { nav.open(Screen.Search) } }
                    itemsIndexed(data.views) { _, v ->
                        FocusButton(v.name, primary = false) { nav.open(Screen.Library(v.id, v.name, v.collectionType)) }
                    }
                    item { FocusButton(stringResource(R.string.profiles), primary = false) { nav.reset(Screen.Profiles) } }
                }
            }
            if (featured != null) item {
                Hero(api, featured) {
                    Text(featured.overview.orEmpty(), maxLines = 2, overflow = TextOverflow.Ellipsis)
                    FocusButton(stringResource(R.string.play), Modifier.initialFocus()) {
                        if (featured.isPlayable) nav.open(Screen.Player(featured.id, false))
                        else nav.open(Screen.Detail(featured.id))
                    }
                }
            }
            if (data.shelves.isEmpty()) item { Text(stringResource(R.string.empty), Modifier.padding(24.dp)) }
            itemsIndexed(data.shelves) { _, shelf -> ShelfRow(api, shelf, nav) }
        }
    }
}

@Composable
private fun PosterGrid(api: Jellyfin, items: List<Item>, nav: Navigator, footer: (@Composable () -> Unit)? = null) {
    LazyVerticalGrid(
        GridCells.Adaptive(116.dp), Modifier.fillMaxSize(), contentPadding = PaddingValues(20.dp),
        horizontalArrangement = Arrangement.spacedBy(14.dp), verticalArrangement = Arrangement.spacedBy(16.dp),
    ) {
        itemsIndexed(items, key = { _, it -> it.id }) { i, item ->
            PosterCard(api, item, Modifier.initialFocus(i == 0), width = 140.dp) {
                nav.open(if (item.isFolder) Screen.Library(item.id, item.name) else Screen.Detail(item.id))
            }
        }
        if (footer != null) item(span = { GridItemSpan(maxLineSpan) }) { footer() }
    }
}

@Composable
fun LibraryScreen(api: Jellyfin, nav: Navigator, screen: Screen.Library, onExpired: () -> Unit) {
    Load(screen.id, { api.library(screen.id, screen.collectionType, 0) }, onExpired) { first ->
        var items by remember { mutableStateOf(first.items) }
        var loading by remember { mutableStateOf(false) }
        val scope = rememberCoroutineScope()
        Column {
            Text(screen.name, Modifier.padding(start = 20.dp, top = 12.dp), style = MaterialTheme.typography.headlineSmall)
            if (items.isEmpty()) Text(stringResource(R.string.empty), Modifier.padding(20.dp))
            PosterGrid(api, items, nav, if (items.size < first.total) ({
                FocusButton(stringResource(R.string.more), primary = false) {
                    if (!loading) {
                        loading = true
                        scope.launch {
                            try {
                                items = items + api.library(screen.id, screen.collectionType, items.size).items
                            } catch (e: CancellationException) {
                                throw e
                            } catch (e: Exception) {
                                // Przycisk zostaje, można spróbować ponownie.
                            }
                            loading = false
                        }
                    }
                }
            }) else null)
        }
    }
}

@Composable
fun SearchScreen(api: Jellyfin, nav: Navigator, onExpired: () -> Unit) {
    var query by rememberSaveable { mutableStateOf("") }
    var term by remember { mutableStateOf(query) }
    LaunchedEffect(query) { delay(500); term = query }
    Column(Modifier.fillMaxSize()) {
        OutlinedTextField(
            query, { query = it }, Modifier.fillMaxWidth().padding(20.dp).initialFocus(),
            label = { Text(stringResource(R.string.search)) }, singleLine = true,
        )
        if (term.isNotBlank()) Row(Modifier.fillMaxSize()) {
            Load(term, { api.search(term.trim()) }, onExpired) { found ->
                if (found.isEmpty()) Text(stringResource(R.string.empty), Modifier.padding(20.dp))
                LazyRow(contentPadding = PaddingValues(20.dp), horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                    itemsIndexed(found) { _, item -> PosterCard(api, item) { nav.open(Screen.Detail(item.id)) } }
                }
            }
        }
    }
}
