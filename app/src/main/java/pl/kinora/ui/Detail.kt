package pl.kinora.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import pl.kinora.R
import pl.kinora.data.Item
import pl.kinora.data.Jellyfin
import pl.kinora.data.TICKS_PER_SECOND
import pl.kinora.data.formatTime

@Composable
fun DetailScreen(api: Jellyfin, nav: Navigator, id: String, onExpired: () -> Unit) {
    Load(id, { api.item(id) }, onExpired) { item ->
        LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(bottom = 32.dp)) {
            item {
                Hero(api, item) {
                    if (item.type == "Episode") Text(item.label)
                    val minutes = item.runTimeTicks?.let { it / TICKS_PER_SECOND / 60 }
                    Text(listOfNotNull(item.year?.toString(), minutes?.let { "$it min" }).joinToString(" · "))
                    if (item.isPlayable) Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                        val resume = item.resumeTicks
                        val label = if (resume > 0) stringResource(R.string.resume_from, formatTime(resume / TICKS_PER_SECOND))
                        else stringResource(R.string.play)
                        FocusButton(label, Modifier.initialFocus()) { nav.open(Screen.Player(item.id, false)) }
                        if (resume > 0) {
                            FocusButton(stringResource(R.string.from_start), primary = false) {
                                nav.open(Screen.Player(item.id, true))
                            }
                        }
                    }
                }
            }
            item { Text(item.overview.orEmpty(), Modifier.padding(24.dp, 8.dp)) }
            if (item.type == "Series") item { Seasons(api, nav, item, onExpired) }
        }
    }
}

@Composable
private fun Seasons(api: Jellyfin, nav: Navigator, series: Item, onExpired: () -> Unit) {
    Box(Modifier.heightIn(min = 320.dp, max = 420.dp)) { Load(series.id, { api.seasons(series.id) }, onExpired) { seasons ->
        var selected by rememberSaveable { mutableStateOf<String?>(null) }
        val season = selected ?: seasons.firstOrNull()?.id ?: return@Load
        Column {
            LazyRow(contentPadding = PaddingValues(24.dp, 8.dp), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                items(seasons) { s ->
                    FocusButton(s.name, Modifier.initialFocus(s.id == season), primary = s.id == season) { selected = s.id }
                }
            }
            Box(Modifier.heightIn(min = 260.dp)) {
                Load(season, { api.episodes(series.id, season) }, onExpired) { episodes ->
                    LazyRow(contentPadding = PaddingValues(24.dp, 12.dp), horizontalArrangement = Arrangement.spacedBy(16.dp)) {
                        items(episodes, key = { it.id }) { e ->
                            PosterCard(api, e) { nav.open(Screen.Detail(e.id)) }
                        }
                    }
                }
            }
        }
    } }
}
