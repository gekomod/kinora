package pl.kinora.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import coil.compose.AsyncImage
import coil.request.ImageRequest
import pl.kinora.R
import pl.kinora.data.Ask
import pl.kinora.data.Jellyfin

private val statusNames = mapOf(
    "new" to R.string.ask_waiting, "accepted" to R.string.ask_accepted, "rejected" to R.string.ask_rejected, "done" to R.string.ask_done,
)

/** Tytuł spoza biblioteki, o który można poprosić, albo własna prośba. */
@Composable
fun AskCard(api: Jellyfin, ask: Ask, modifier: Modifier = Modifier, onClick: () -> Unit) {
    Column(modifier) {
        Box(
            Modifier.fillMaxWidth().aspectRatio(2f / 3f).tvFocus().clip(Card).background(Panel)
                .border(1.dp, Line, Card).clickable(onClick = onClick).testTag("ask-${ask.key}"),
        ) {
            Text(ask.title, Modifier.align(Alignment.Center).padding(8.dp), textAlign = TextAlign.Center)
            api.askPoster(ask)?.let { url ->
                val request = ImageRequest.Builder(LocalContext.current).data(url).addHeader("Authorization", api.playerAuthorization()).build()
                AsyncImage(request, null, Modifier.fillMaxSize(), contentScale = ContentScale.Crop)
            }
            Text(
                stringResource(statusNames[ask.status] ?: R.string.ask_send),
                Modifier.align(Alignment.BottomCenter).padding(6.dp).clip(Pill)
                    .then(if (ask.status == null) Modifier.background(AccentBrush) else Modifier.background(Color(0xE617242D)))
                    .padding(horizontal = 10.dp, vertical = 3.dp),
                fontSize = 11.sp, maxLines = 1, color = Color.White,
            )
        }
        Text(ask.name, Modifier.padding(top = 6.dp), maxLines = 1, overflow = TextOverflow.Ellipsis, fontSize = 12.sp, color = Muted)
    }
}

/** Pytanie przed wysłaniem lub wycofaniem. Fokus zaczyna na „Anuluj”, żeby przypadkowe OK niczego nie wysłało. */
@Composable
fun AskDialog(ask: Ask, onDismiss: () -> Unit, onConfirm: () -> Unit) {
    val withdraw = ask.status != null
    AlertDialog(
        onDismissRequest = onDismiss,
        modifier = Modifier.testTag("ask-dialog").noKeyboard(),
        title = { Text(ask.name) },
        text = {
            val text = if (withdraw) stringResource(R.string.ask_withdraw_hint) else ask.overview.orEmpty()
            Text(text, maxLines = 8, overflow = TextOverflow.Ellipsis)
        },
        confirmButton = { FocusButton(stringResource(if (withdraw) R.string.ask_withdraw else R.string.ask_send), onClick = onConfirm) },
        dismissButton = { FocusButton(stringResource(R.string.cancel), Modifier.initialFocus(), primary = false, onClick = onDismiss) },
    )
}

@Composable
fun AskProblem(ask: Ask, message: Int, onClose: () -> Unit) {
    AlertDialog(
        onDismissRequest = onClose,
        modifier = Modifier.testTag("ask-problem").noKeyboard(),
        title = { Text(ask.name) },
        text = { Text(stringResource(message)) },
        confirmButton = { FocusButton(stringResource(R.string.ok), Modifier.initialFocus(), onClick = onClose) },
    )
}
