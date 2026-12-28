package pl.kinora.player

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import java.text.NumberFormat
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.Deferred
import kotlinx.coroutines.launch
import pl.kinora.R
import pl.kinora.data.HttpError
import pl.kinora.data.RemoteSubtitle
import pl.kinora.data.Settings
import pl.kinora.ui.Card
import pl.kinora.ui.FocusButton
import pl.kinora.ui.Muted
import pl.kinora.ui.initialFocus
import pl.kinora.ui.noKeyboard
import pl.kinora.ui.tvFocus

private val LANGUAGES = listOf("pl" to R.string.subs_pl, "en" to R.string.subs_en, "de" to R.string.subs_de)

private fun message(error: Exception) = if ((error as? HttpError)?.code == 403) R.string.subs_denied else R.string.error_network

/** Szukanie napisów przez serwer. Szuka od razu: w preferowanym języku napisów, a bez niego w języku aplikacji. */
@Composable
internal fun SubtitleSearch(
    find: suspend (String) -> List<RemoteSubtitle>,
    download: (RemoteSubtitle) -> Deferred<Result<Boolean>>,
    onClose: () -> Unit,
) {
    val context = LocalContext.current
    val locale = LocalConfiguration.current.locales[0]
    val scope = rememberCoroutineScope()
    val codes = LANGUAGES.map { it.first }
    var language by remember { mutableStateOf(listOf(Settings(context).subtitles, locale.language).firstOrNull { it in codes } ?: "en") }
    var found by remember { mutableStateOf<List<RemoteSubtitle>?>(null) }
    var problem by remember { mutableStateOf<Int?>(null) }
    var downloading by remember { mutableStateOf(false) }

    LaunchedEffect(language) {
        found = null
        problem = null
        try {
            found = find(language)
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            problem = message(e)
        }
    }

    fun pick(subtitle: RemoteSubtitle) {
        if (downloading) return
        downloading = true
        problem = null
        val job = download(subtitle)
        scope.launch {
            try {
                if (job.await().getOrThrow()) onClose() else problem = R.string.subs_missing
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                problem = message(e)
            }
            downloading = false
        }
    }

    AlertDialog(
        onDismissRequest = onClose,
        modifier = Modifier.noKeyboard(),
        confirmButton = { FocusButton(stringResource(R.string.done), onClick = onClose) },
        title = { Text(stringResource(R.string.subs_search)) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    LANGUAGES.forEach { (code, name) ->
                        FocusButton(stringResource(name), Modifier.initialFocus(code == language), primary = code == language) {
                            if (!downloading) language = code
                        }
                    }
                }
                val list = found
                problem?.let { Text(stringResource(it), color = Color.White) }
                if (downloading) Text(stringResource(R.string.subs_loading), color = Color.White)
                if (downloading || (list == null && problem == null)) CircularProgressIndicator(Modifier.align(Alignment.CenterHorizontally))
                if (list != null && list.isEmpty() && problem == null) Text(stringResource(R.string.subs_none), color = Color.White)
                if (list != null && !downloading) LazyColumn(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    items(list) { subtitle ->
                        Column(
                            Modifier.fillMaxWidth().tvFocus().clip(Card).background(Color(0x9917242D))
                                .clickable { pick(subtitle) }.padding(14.dp, 9.dp),
                        ) {
                            Text(subtitle.name, color = Color.White, fontSize = 14.sp, fontWeight = FontWeight.SemiBold, maxLines = 2, overflow = TextOverflow.Ellipsis)
                            val details = listOfNotNull(
                                stringResource(R.string.subs_match).takeIf { subtitle.matchesFile == true },
                                subtitle.downloads?.let { stringResource(R.string.subs_downloads, NumberFormat.getIntegerInstance(locale).format(it)) },
                            )
                            if (details.isNotEmpty()) Text(details.joinToString("  •  "), color = Muted, fontSize = 12.sp)
                        }
                    }
                }
            }
        },
    )
}
