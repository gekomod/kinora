package pl.kinora.ui

import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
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
import androidx.compose.ui.composed
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.scale
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import coil.compose.AsyncImage
import kotlin.coroutines.cancellation.CancellationException
import pl.kinora.R
import pl.kinora.data.HttpError
import pl.kinora.data.Item
import pl.kinora.data.Jellyfin

/** Podświetlenie dla pilota: powiększenie i jasna ramka. Musi stać przed clickable. */
fun Modifier.tvFocus(shape: Shape = RoundedCornerShape(10.dp)): Modifier = composed {
    var focused by remember { mutableStateOf(false) }
    val scale by animateFloatAsState(if (focused) 1.07f else 1f, label = "focus")
    onFocusChanged { focused = it.hasFocus }
        .scale(scale)
        .border(BorderStroke(3.dp, if (focused) Color.White else Color.Transparent), shape)
}

/** Daje fokus po pojawieniu się, żeby pilot miał od czego zacząć. */
fun Modifier.initialFocus(enabled: Boolean = true): Modifier = composed {
    val requester = remember { FocusRequester() }
    LaunchedEffect(Unit) { if (enabled) runCatching { requester.requestFocus() } }
    focusRequester(requester)
}

@Composable
fun FocusButton(text: String, modifier: Modifier = Modifier, primary: Boolean = true, onClick: () -> Unit) {
    Button(
        onClick = onClick,
        modifier = modifier.tvFocus(RoundedCornerShape(50)),
        colors = if (primary) ButtonDefaults.buttonColors(containerColor = Accent, contentColor = Night)
        else ButtonDefaults.buttonColors(containerColor = Color(0x33FFFFFF), contentColor = Color.White),
    ) { Text(text) }
}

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
        current == null -> Box(Modifier.fillMaxSize(), Alignment.Center) { CircularProgressIndicator() }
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
fun PosterCard(api: Jellyfin, item: Item, modifier: Modifier = Modifier, width: Dp = 124.dp, onClick: () -> Unit) {
    Column(modifier.width(width)) {
        Box(
            Modifier.fillMaxWidth().aspectRatio(2f / 3f).tvFocus().clip(RoundedCornerShape(10.dp))
                .background(Deep).clickable(onClick = onClick),
        ) {
            Text(item.name, Modifier.align(Alignment.Center).padding(8.dp), textAlign = TextAlign.Center)
            AsyncImage(api.poster(item), item.name, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
            val run = item.runTimeTicks ?: 0
            if (item.resumeTicks > 0 && run > 0) {
                Box(
                    Modifier.align(Alignment.BottomStart)
                        .fillMaxWidth((item.resumeTicks.toFloat() / run).coerceIn(0f, 1f)).height(5.dp).background(Accent),
                )
            }
        }
        Text(
            item.label, Modifier.padding(top = 8.dp), maxLines = 2, overflow = TextOverflow.Ellipsis,
            style = MaterialTheme.typography.bodySmall,
        )
    }
}
