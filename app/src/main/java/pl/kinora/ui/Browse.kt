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
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.lazy.grid.itemsIndexed
import androidx.compose.foundation.lazy.grid.rememberLazyGridState
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Search
import androidx.compose.material3.Icon
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.runtime.withFrameNanos
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import pl.kinora.R
import pl.kinora.data.Ask
import pl.kinora.data.HttpError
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
        Load(term.trim(), { if (term.isBlank()) api.suggestions() else api.search(term.trim()) }, onExpired) { Found(api, nav, it, term.trim(), onExpired) }
    }
}

/** Wyniki, a pod nimi tytuły spoza biblioteki, o które można poprosić. Bez wpisanego tekstu: własne prośby. */
@Composable
private fun Found(api: Jellyfin, nav: Navigator, found: List<Item>, term: String, onExpired: () -> Unit) {
    val scope = rememberCoroutineScope()
    val grid = rememberLazyGridState()
    val first = remember { FocusRequester() }
    var asks by remember { mutableStateOf(emptyList<Ask>()) }
    var picked by remember { mutableStateOf<Ask?>(null) }
    var problem by remember { mutableStateOf<Pair<Ask, Int>?>(null) }

    suspend fun refresh() {
        try {
            asks = api.asks(term)
        } catch (e: HttpError) {
            onExpired()
        }
    }
    LaunchedEffect(Unit) { refresh() }

    fun send(ask: Ask) {
        picked = null
        scope.launch {
            try {
                if (ask.status == null) api.ask(ask) else ask.id?.let { api.withdraw(it) }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                val code = (e as? HttpError)?.code
                // 404: prośby już nie ma, wystarczy odświeżyć listę.
                if (code == 401) return@launch onExpired()
                if (code != 404) problem = ask to if (code == 409) R.string.ask_refused else R.string.error_network
            }
            refresh()
            // Wycofany kafel znika razem z fokusem.
            if (asks.none { it.key == ask.key }) {
                grid.requestScrollToItem(0)
                repeat(2) { withFrameNanos {} }
                runCatching { first.requestFocus() }
            }
        }
    }

    LazyVerticalGrid(
        GridCells.Adaptive(104.dp), Modifier.fillMaxSize().testTag("found"), grid, contentPadding = PaddingValues(16.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp), verticalArrangement = Arrangement.spacedBy(14.dp),
    ) {
        itemsIndexed(found, key = { _, it -> it.id }) { i, item ->
            PosterCard(api, item, if (i == 0) Modifier.focusRequester(first).initialFocus() else Modifier, width = 160.dp) {
                nav.open(if (item.isFolder) Screen.Library(item.id, item.name) else Screen.Detail(item.id))
            }
        }
        if (found.isEmpty()) item(span = { GridItemSpan(maxLineSpan) }) { Text(stringResource(R.string.empty), color = Muted) }
        if (asks.isNotEmpty()) {
            item(key = "asks", span = { GridItemSpan(maxLineSpan) }) {
                Text(
                    stringResource(if (term.isEmpty()) R.string.asks_mine else R.string.asks_missing),
                    Modifier.padding(top = 10.dp), fontSize = 18.sp, fontWeight = FontWeight.Bold,
                )
            }
            items(asks, key = { "ask-" + it.key }) { ask ->
                AskCard(api, ask) {
                    when (ask.status) {
                        "done" -> ask.itemId?.let { nav.open(Screen.Detail(it)) }
                        "new", "accepted" -> if (ask.id != null) picked = ask
                        null -> picked = ask
                        else -> Unit
                    }
                }
            }
        }
    }
    picked?.let { ask -> AskDialog(ask, onDismiss = { picked = null }) { send(ask) } }
    problem?.let { (ask, message) -> AskProblem(ask, message) { problem = null } }
}
