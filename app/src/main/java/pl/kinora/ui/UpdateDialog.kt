package pl.kinora.ui

import android.content.Context
import android.content.Intent
import android.os.Build
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.DialogProperties
import androidx.core.content.FileProvider
import java.io.File
import java.io.IOException
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Job
import kotlinx.coroutines.launch
import pl.kinora.BuildConfig
import pl.kinora.R
import pl.kinora.data.Settings
import pl.kinora.data.Update
import pl.kinora.data.Updates

object AppUpdate {
    var offered by mutableStateOf<Update?>(null)
        private set
    private var checked = false

    private suspend fun find() = Updates.check(BuildConfig.VERSION_CODE, Updates.files(Build.VERSION.SDK_INT, Build.SUPPORTED_ABIS.toList()))

    /** Raz na uruchomienie, po cichu. Odłożona wersja nie wraca, dopiero następna. */
    suspend fun onStart(context: Context) {
        if (checked || Updates.source.isEmpty()) return
        checked = true
        val found = try { find() } catch (e: IOException) { null } ?: return
        if (found.build != Settings(context).skippedUpdate) offered = found
    }

    /** Z ustawień. False: nie ma nic nowszego. */
    suspend fun ask(): Boolean {
        offered = find()
        return offered != null
    }

    fun later(context: Context) {
        offered?.let { Settings(context).skippedUpdate = it.build }
        offered = null
    }
}

/** Pobranie i przekazanie pliku instalatorowi systemu; zgodę na instalację zawsze daje użytkownik. */
@Composable
fun UpdateDialog(update: Update) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()
    var job by remember { mutableStateOf<Job?>(null) }
    var progress by remember { mutableFloatStateOf(0f) }
    var failed by remember { mutableStateOf(false) }
    val later = {
        job?.cancel()
        AppUpdate.later(context)
    }
    val install = {
        failed = false
        progress = 0f
        job = scope.launch {
            try {
                val file = Updates.download(update, File(context.cacheDir, "updates")) { progress = it }
                val uri = FileProvider.getUriForFile(context, "${context.packageName}.files", file)
                context.startActivity(
                    Intent(Intent.ACTION_VIEW).setDataAndType(uri, "application/vnd.android.package-archive")
                        .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION),
                )
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                failed = true
            }
            job = null
        }
    }
    if (job != null) NoScreensaver()
    AlertDialog(
        onDismissRequest = later,
        modifier = Modifier.testTag("update").noKeyboard(),
        properties = DialogProperties(dismissOnClickOutside = false),
        title = { Text(stringResource(R.string.update_title, update.version)) },
        text = {
            Column(Modifier.fillMaxWidth(), Arrangement.spacedBy(12.dp)) {
                Text(stringResource(if (failed) R.string.update_failed else if (job != null) R.string.update_loading else R.string.update_hint))
                if (job != null) LinearProgressIndicator({ progress }, Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            if (job == null) FocusButton(stringResource(if (failed) R.string.retry else R.string.update_now), Modifier.initialFocus()) { install() }
        },
        dismissButton = {
            FocusButton(stringResource(if (job != null) R.string.cancel else R.string.update_later), primary = false) {
                // Przerwanie pobierania nie jest jeszcze rezygnacją z tej wersji.
                if (job != null) { job?.cancel(); job = null } else later()
            }
        },
    )
}
