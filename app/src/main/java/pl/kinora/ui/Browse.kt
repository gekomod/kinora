package pl.kinora.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.GridItemSpan
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.itemsIndexed
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Search
import androidx.compose.material3.Icon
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
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import pl.kinora.R
import pl.kinora.data.Item
import pl.kinora.data.Jellyfin

@Composable
private fun PosterGrid(api: Jellyfin, items: List<Item>, nav: Navigator, footer: (@Composable () -> Unit)? = null) {
    LazyVerticalGrid(
        GridCells.Adaptive(104.dp), Modifier.fillMaxSize(), contentPadding = PaddingValues(16.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp), verticalArrangement = Arrangement.spacedBy(14.dp),
    ) {
        itemsIndexed(items, key = { _, it -> it.id }) { i, item ->
            PosterCard(api, item, Modifier.initialFocus(i == 0), width = 160.dp) {
                nav.open(if (item.isFolder) Screen.Library(item.id, item.name) else Screen.Detail(item.id))
            }
        }
        if (footer != null) item(span = { GridItemSpan(maxLineSpan) }) { footer() }
    }
}

@Composable
private fun Page(title: String, content: @Composable () -> Unit) {
    Column(Modifier.fillMaxSize().statusBarsPadding()) {
        Text(title, Modifier.padding(16.dp, 14.dp, 16.dp, 4.dp), fontSize = 24.sp, fontWeight = FontWeight.Bold)
        content()
    }
}

@Composable
private fun Items(api: Jellyfin, nav: Navigator, items: List<Item>) {
    if (items.isEmpty()) Text(stringResource(R.string.empty), Modifier.padding(16.dp), color = Muted)
    else PosterGrid(api, items, nav)
}

@Composable
fun LibrariesScreen(api: Jellyfin, nav: Navigator, onExpired: () -> Unit) {
    Page(stringResource(R.string.library)) {
        Load(api, { api.views().filter { it.isVideoLibrary } }, onExpired) { views ->
            Column(Modifier.padding(16.dp), Arrangement.spacedBy(12.dp)) {
                views.forEach { v ->
                    FocusButton(v.name, Modifier.fillMaxWidth(), primary = false) { nav.open(Screen.Library(v.id, v.name, v.collectionType)) }
                }
                FocusButton(stringResource(R.string.my_list), Modifier.fillMaxWidth()) { nav.open(Screen.Favorites) }
            }
        }
    }
}

@Composable
fun FavoritesScreen(api: Jellyfin, nav: Navigator, onExpired: () -> Unit) {
    Page(stringResource(R.string.my_list)) {
        Load(api, { api.favorites() }, onExpired) { Items(api, nav, it) }
    }
}

@Composable
fun LibraryScreen(api: Jellyfin, nav: Navigator, screen: Screen.Library, onExpired: () -> Unit) {
    Page(screen.name) {
        Load(screen.id, { api.library(screen.id, screen.collectionType, 0) }, onExpired) { first ->
            var items by remember { mutableStateOf(first.items) }
            var loading by remember { mutableStateOf(false) }
            val scope = rememberCoroutineScope()
            if (items.isEmpty()) Text(stringResource(R.string.empty), Modifier.padding(16.dp), color = Muted)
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
fun DiscoverScreen(api: Jellyfin, nav: Navigator, onExpired: () -> Unit) {
    var query by rememberSaveable { mutableStateOf("") }
    var term by remember { mutableStateOf(query) }
    LaunchedEffect(query) { delay(500); term = query }
    Page(stringResource(R.string.discover)) {
        OutlinedTextField(
            query, { query = it }, Modifier.fillMaxWidth().padding(16.dp, 8.dp),
            placeholder = { Text(stringResource(R.string.search), color = Muted) },
            leadingIcon = { Icon(Icons.Rounded.Search, null, tint = Muted) },
            singleLine = true, shape = Pill,
        )
        Load(term.trim(), { if (term.isBlank()) api.suggestions() else api.search(term.trim()) }, onExpired) { Items(api, nav, it) }
    }
}
