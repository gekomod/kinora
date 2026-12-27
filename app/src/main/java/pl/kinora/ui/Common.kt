package pl.kinora.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import coil.compose.AsyncImage
import kotlin.coroutines.cancellation.CancellationException
import pl.kinora.R
import pl.kinora.data.HttpError
import pl.kinora.data.Item
import pl.kinora.data.Jellyfin
import pl.kinora.data.formatDuration
import pl.kinora.data.isNew

@Composable
fun <T> Load(key: Any, load: suspend () -> T, onExpired: () -> Unit, content: @Composable (T) -> Unit) {
    var attempt by remember { mutableIntStateOf(0) }
    var result by remember(key) { mutableStateOf<Result<T>?>(null) }
    LaunchedEffect(key, attempt) {
        result = try {
            Result.success(load())
        } catch (e: CancellationException) {
            throw e
        } catch (e: HttpError) {
            if (e.code == 401) { onExpired(); return@LaunchedEffect }
            Result.failure(e)
        } catch (e: Exception) {
            Result.failure(e)
        }
    }
    val current = result
    when {
        current == null -> Box(Modifier.fillMaxSize(), Alignment.Center) { CircularProgressIndicator(color = Accent) }
        current.isSuccess -> content(current.getOrThrow())
        else -> Column(Modifier.fillMaxSize(), Arrangement.Center, Alignment.CenterHorizontally) {
            Text(stringResource(R.string.error_network))
            FocusButton(stringResource(R.string.retry), Modifier.padding(16.dp).initialFocus()) {
                result = null
                attempt++
            }
        }
    }
}

@Composable
fun NewBadge(item: Item, modifier: Modifier) {
    if (!item.isNew()) return
    Text(
        stringResource(R.string.new_badge),
        modifier.padding(top = 5.dp).clip(Pill).background(Color(0xFFD9822B)).padding(horizontal = 8.dp, vertical = 1.dp),
        fontSize = 9.sp, fontWeight = FontWeight.Bold, color = Color.White,
    )
}

@Composable
private fun Progress(item: Item, modifier: Modifier) {
    val run = item.runTimeTicks ?: 0
    if (item.resumeTicks <= 0 || run <= 0) return
    Box(modifier.fillMaxWidth().height(4.dp).clip(Pill).background(Color(0x66FFFFFF))) {
        Box(Modifier.fillMaxWidth((item.resumeTicks.toFloat() / run).coerceIn(0f, 1f)).height(4.dp).background(AccentBrush))
    }
}

@Composable
fun PosterCard(api: Jellyfin, item: Item, modifier: Modifier = Modifier, width: Dp = 112.dp, onClick: () -> Unit) {
    Column(modifier.width(width)) {
        Box(
            Modifier.fillMaxWidth().aspectRatio(2f / 3f).tvFocus().clip(Card).background(Panel)
                .border(1.dp, Line, Card).clickable(onClick = onClick),
        ) {
            Text(item.name, Modifier.align(Alignment.Center).padding(8.dp), textAlign = TextAlign.Center)
            AsyncImage(api.poster(item), item.name, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
            Progress(item, Modifier.align(Alignment.BottomStart).padding(8.dp))
            NewBadge(item, Modifier.align(Alignment.TopCenter))
        }
        Text(item.label, Modifier.padding(top = 6.dp), maxLines = 1, overflow = TextOverflow.Ellipsis, fontSize = 12.sp, color = Muted)
    }
}

/** Plakat bez podpisu, jak na stronie głównej. */
@Composable
fun Tile(api: Jellyfin, item: Item, width: Dp, onClick: () -> Unit) {
    Box(
        Modifier.width(width).aspectRatio(0.72f).tvFocus().clip(Card).background(Panel)
            .border(1.dp, Line, Card).clickable(onClick = onClick),
    ) {
        Text(item.name, Modifier.align(Alignment.Center).padding(6.dp), textAlign = TextAlign.Center, fontSize = 11.sp)
        AsyncImage(api.poster(item), item.name, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
        Progress(item, Modifier.align(Alignment.BottomStart).padding(6.dp))
        NewBadge(item, Modifier.align(Alignment.TopCenter))
    }
}

/** Logo tytułu, a bez niego (albo gdy się nie wczyta) sam tytuł. */
@Composable
private fun TitleLogo(api: Jellyfin, item: Item, modifier: Modifier = Modifier) {
    val name = item.seriesName ?: item.name
    val logo = api.logo(item)
    var failed by remember(logo) { mutableStateOf(false) }
    if (logo != null && !failed) {
        AsyncImage(logo, name, modifier.height(48.dp).widthIn(max = 200.dp), alignment = Alignment.CenterStart, onError = { failed = true })
    } else {
        Text(name, modifier, fontSize = 20.sp, lineHeight = 24.sp, fontWeight = FontWeight.Bold, maxLines = 2, overflow = TextOverflow.Ellipsis)
    }
}

/** Kafel w rzędzie „Kontynuuj oglądanie”. */
@Composable
fun ResumeBanner(api: Jellyfin, item: Item, width: Dp, onClick: () -> Unit) {
    Box(
        Modifier.width(width).height(160.dp).tvFocus().clip(Card).background(Panel).border(1.dp, Line, Card)
            .clickable(onClick = onClick),
    ) {
        AsyncImage(api.backdrop(item) ?: api.poster(item), null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
        Box(Modifier.fillMaxSize().background(Brush.horizontalGradient(listOf(Color(0xEE0B1217), Color(0x660B1217), Color.Transparent))))
        Column(Modifier.fillMaxSize().padding(18.dp), Arrangement.SpaceBetween) {
            TitleLogo(api, item, Modifier.fillMaxWidth(0.7f))
            Box(
                Modifier.size(38.dp).border(1.5.dp, Color.White, CircleShape).clip(CircleShape).background(Color(0x66000000)),
                Alignment.Center,
            ) { Icon(Icons.Rounded.PlayArrow, null, tint = Color.White) }
            Column(Modifier.fillMaxWidth(0.8f)) {
                Progress(item, Modifier.padding(bottom = 6.dp))
                Text(
                    listOfNotNull(
                        item.label.takeIf { item.seriesName != null },
                        listOfNotNull(
                            item.resumeTicks.takeIf { it > 0 }?.let(::formatDuration),
                            item.runTimeTicks?.let(::formatDuration),
                        ).joinToString(" / "),
                    ).joinToString("  •  "),
                    fontSize = 11.sp, color = Muted, maxLines = 1, overflow = TextOverflow.Ellipsis,
                )
            }
        }
    }
}

@Composable
fun SectionTitle(title: String, modifier: Modifier = Modifier, moreLabel: Int = R.string.see_more, more: (() -> Unit)? = null) {
    Row(modifier.fillMaxWidth().padding(start = 16.dp, end = 16.dp, top = 14.dp), verticalAlignment = Alignment.CenterVertically) {
        Box(Modifier.width(3.dp).height(18.dp).clip(RoundedCornerShape(2.dp)).background(AccentBrush))
        Text(title, Modifier.weight(1f).padding(start = 10.dp), fontSize = 18.sp, fontWeight = FontWeight.Bold)
        if (more != null) {
            Text(stringResource(moreLabel) + "  ›", Modifier.clip(Pill).clickable(onClick = more).padding(8.dp), fontSize = 12.sp, color = Muted)
        }
    }
}
