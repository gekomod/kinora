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
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import kotlinx.coroutines.delay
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
fun FavoritesScreen(api: Jellyfin, nav: Navigator, onExpired: () -> Unit) {
    Page(stringResource(R.string.my_list)) {
        Load(api, { api.favorites() }, onExpired) { Items(api, nav, it) }
    }
}

@Composable
fun DiscoverScreen(api: Jellyfin, nav: Navigator, onExpired: () -> Unit) {
    var query by rememberSaveable { mutableStateOf("") }
    var term by remember { mutableStateOf(query) }
    LaunchedEffect(query) { delay(500); term = query }
    Page(stringResource(R.string.discover)) {
        OutlinedTextField(
            query, { query = it }, Modifier.keyboardOnlyHere().fillMaxWidth().padding(16.dp, 8.dp),
            placeholder = { Text(stringResource(R.string.search), color = Muted) },
            leadingIcon = { Icon(Icons.Rounded.Search, null, tint = Muted) },
            singleLine = true, shape = Pill,
        )
        Load(term.trim(), { if (term.isBlank()) api.suggestions() else api.search(term.trim()) }, onExpired) { Items(api, nav, it) }
    }
}
