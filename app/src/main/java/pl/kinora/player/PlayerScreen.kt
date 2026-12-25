package pl.kinora.player

import android.app.Activity
import android.content.Context
import android.content.pm.ActivityInfo
import android.media.AudioManager
import android.view.KeyEvent
import android.view.SurfaceView
import android.view.WindowManager
import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.focusable
import androidx.compose.foundation.gestures.detectDragGestures
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Slider
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.onPreviewKeyEvent
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import androidx.lifecycle.compose.LocalLifecycleOwner
import coil.compose.AsyncImage
import kotlin.math.abs
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.drop
import kotlinx.coroutines.launch
import pl.kinora.R
import pl.kinora.data.Item
import pl.kinora.data.Jellyfin
import pl.kinora.data.TICKS_PER_SECOND
import pl.kinora.data.formatTime
import pl.kinora.ui.FocusButton
import pl.kinora.ui.Load
import pl.kinora.ui.initialFocus

/** Raporty nie mogą zostać anulowane razem z ekranem odtwarzacza. */
private val reportScope = CoroutineScope(SupervisorJob() + Dispatchers.Main)

@Composable
fun PlayerScreen(api: Jellyfin, itemId: String, fromStart: Boolean, onExit: () -> Unit) {
    BackHandler { onExit() }
    Box(Modifier.fillMaxSize().background(Color.Black)) {
        Load(itemId, { api.item(itemId) }, onExit) { item ->
            val source = item.mediaSources.firstOrNull()
            if (source == null) Failure(onExit) else Playback(api, item, source.id, fromStart, onExit)
        }
    }
}

@Composable
private fun Failure(onExit: () -> Unit) {
    Column(Modifier.fillMaxSize().background(Color.Black), Arrangement.Center, Alignment.CenterHorizontally) {
        Text(stringResource(R.string.error_play), color = Color.White)
        FocusButton(stringResource(R.string.back), Modifier.padding(16.dp).initialFocus(), onClick = onExit)
    }
}

@Composable
private fun ImmersiveLandscape() {
    val activity = LocalContext.current as Activity
    DisposableEffect(Unit) {
        val window = activity.window
        val bars = WindowCompat.getInsetsController(window, window.decorView)
        activity.requestedOrientation = ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE
        bars.systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        bars.hide(WindowInsetsCompat.Type.systemBars())
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        onDispose {
            activity.requestedOrientation = ActivityInfo.SCREEN_ORIENTATION_UNSPECIFIED
            bars.show(WindowInsetsCompat.Type.systemBars())
            window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
            window.attributes = window.attributes.apply {
                screenBrightness = WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_NONE
            }
        }
    }
}

@Composable
private fun Playback(api: Jellyfin, item: Item, sourceId: String, fromStart: Boolean, onExit: () -> Unit) {
    val context = LocalContext.current
    val player = remember {
        val external = item.mediaSources.first().streams
            .filter { it.type == "Subtitle" && it.isExternal }
            .map { api.subtitleUrl(item.id, sourceId, it) to (it.title ?: it.language ?: "sub") }
        runCatching {
            MpvPlayer(
                context.applicationContext, api.streamUrl(item.id, sourceId), api.playerAuthorization(),
                if (fromStart) 0.0 else (item.resumeTicks / TICKS_PER_SECOND).toDouble(), external,
            )
        }.getOrNull()
    }
    if (player == null) {
        Failure(onExit)
        return
    }
    ImmersiveLandscape()

    var failed by remember { mutableStateOf(false) }
    var controls by remember { mutableStateOf(true) }
    var activity by remember { mutableIntStateOf(0) }
    var menu by remember { mutableStateOf<String?>(null) }
    val exit by rememberUpdatedState(onExit)

    fun report(kind: Jellyfin.Report) {
        // Bez załadowanego pliku nie nadpisujemy zapisanej pozycji.
        if (!player.loaded) return
        val ticks = (player.position * TICKS_PER_SECOND).toLong()
        val paused = player.paused
        reportScope.launch { runCatching { api.report(kind, item.id, sourceId, ticks, paused) } }
    }

    DisposableEffect(player) {
        player.onFinished = { exit() }
        player.onError = { failed = true }
        onDispose {
            report(Jellyfin.Report.STOP)
            player.release()
        }
    }
    val lifecycle = LocalLifecycleOwner.current.lifecycle
    DisposableEffect(lifecycle) {
        val observer = LifecycleEventObserver { _, event -> if (event == Lifecycle.Event.ON_STOP) player.pause() }
        lifecycle.addObserver(observer)
        onDispose { lifecycle.removeObserver(observer) }
    }
    LaunchedEffect(player.loaded) {
        if (!player.loaded) return@LaunchedEffect
        report(Jellyfin.Report.START)
        while (true) {
            delay(10_000)
            report(Jellyfin.Report.PROGRESS)
        }
    }
    LaunchedEffect(player) { snapshotFlow { player.paused }.drop(1).collect { report(Jellyfin.Report.PROGRESS) } }
    LaunchedEffect(controls, activity, player.paused, menu) {
        if (controls && !player.paused && menu == null) {
            delay(5_000)
            controls = false
        }
    }

    val root = remember { FocusRequester() }
    val playButton = remember { FocusRequester() }
    LaunchedEffect(controls, menu) {
        if (menu == null) runCatching { if (controls) playButton.requestFocus() else root.requestFocus() }
    }
    BackHandler(enabled = controls && !player.paused) { controls = false }

    fun handleKey(key: KeyEvent): Boolean {
        if (failed || key.action != KeyEvent.ACTION_DOWN) return false
        activity++
        when (key.keyCode) {
            KeyEvent.KEYCODE_MEDIA_PLAY_PAUSE -> player.togglePause()
            KeyEvent.KEYCODE_MEDIA_PLAY -> player.play()
            KeyEvent.KEYCODE_MEDIA_PAUSE -> player.pause()
            KeyEvent.KEYCODE_MEDIA_FAST_FORWARD -> player.seekBy(30)
            KeyEvent.KEYCODE_MEDIA_REWIND -> player.seekBy(-10)
            else -> {
                if (controls) return false
                when (key.keyCode) {
                    KeyEvent.KEYCODE_DPAD_LEFT -> player.seekBy(-10)
                    KeyEvent.KEYCODE_DPAD_RIGHT -> player.seekBy(10)
                    KeyEvent.KEYCODE_DPAD_CENTER, KeyEvent.KEYCODE_ENTER -> { player.togglePause(); controls = true }
                    KeyEvent.KEYCODE_DPAD_UP, KeyEvent.KEYCODE_DPAD_DOWN -> controls = true
                    else -> return false
                }
            }
        }
        return true
    }

    Box(Modifier.fillMaxSize().onPreviewKeyEvent { handleKey(it.nativeKeyEvent) }.focusRequester(root).focusable()) {
        AndroidView({ SurfaceView(it).apply { holder.addCallback(player) } }, Modifier.fillMaxSize())
        Box(
            Modifier.fillMaxSize()
                .pointerInput(Unit) {
                    detectTapGestures(
                        onTap = { controls = !controls },
                        onDoubleTap = { player.seekBy(if (it.x < size.width / 2) -10 else 10) },
                    )
                }
                .pointerInput(Unit) { gestures(context as Activity, player) },
        )
        if (player.buffering) CircularProgressIndicator(Modifier.align(Alignment.Center))
        if (controls) Controls(api, item, player, playButton, onMenu = { menu = it }, onExit = onExit, onUse = { activity++ })
        if (failed) Failure(onExit)
    }

    menu?.let { type -> TrackMenu(player, type) { menu = null } }
}

/** Przesunięcie w poziomie przewija; w pionie: lewa połowa to jasność, prawa głośność. */
private suspend fun androidx.compose.ui.input.pointer.PointerInputScope.gestures(activity: Activity, player: MpvPlayer) {
    val audio = activity.getSystemService(Context.AUDIO_SERVICE) as AudioManager
    var dx = 0f
    var dy = 0f
    var horizontal: Boolean? = null
    var left = false
    detectDragGestures(
        onDragStart = { dx = 0f; dy = 0f; horizontal = null; left = it.x < size.width / 2 },
        // Pełna szerokość ekranu to 3 minuty.
        onDragEnd = { if (horizontal == true) player.seekBy((dx / size.width * 180).toInt()) },
    ) { change, amount ->
        change.consume()
        dx += amount.x
        dy += amount.y
        if (horizontal == null) horizontal = abs(dx) > abs(dy)
        if (horizontal == false) {
            val step = size.height / 20f
            if (abs(dy) < step) return@detectDragGestures
            val up = dy < 0
            dy = 0f
            if (left) {
                val window = activity.window
                window.attributes = window.attributes.apply {
                    val now = if (screenBrightness < 0) 0.5f else screenBrightness
                    screenBrightness = (now + if (up) 0.05f else -0.05f).coerceIn(0.01f, 1f)
                }
            } else {
                audio.adjustStreamVolume(
                    AudioManager.STREAM_MUSIC,
                    if (up) AudioManager.ADJUST_RAISE else AudioManager.ADJUST_LOWER,
                    AudioManager.FLAG_SHOW_UI,
                )
            }
        }
    }
}

@Composable
private fun Controls(
    api: Jellyfin,
    item: Item,
    player: MpvPlayer,
    playButton: FocusRequester,
    onMenu: (String) -> Unit,
    onExit: () -> Unit,
    onUse: () -> Unit,
) {
    Box(Modifier.fillMaxSize().background(Color(0x66000000)).padding(32.dp)) {
        Column(Modifier.align(Alignment.TopStart)) {
            val logo = api.logo(item)
            if (logo != null) {
                AsyncImage(logo, item.name, Modifier.height(80.dp).widthIn(max = 280.dp), alignment = Alignment.TopStart)
            } else {
                Text(item.seriesName ?: item.name, style = MaterialTheme.typography.headlineMedium, color = Color.White)
            }
            if (item.type == "Episode") Text(item.label, color = Color.White)
        }
        Column(Modifier.align(Alignment.BottomCenter).fillMaxWidth()) {
            var scrub by remember { mutableFloatStateOf(-1f) }
            val duration = player.duration.toFloat().coerceAtLeast(1f)
            Slider(
                value = if (scrub >= 0) scrub else player.position.toFloat().coerceIn(0f, duration),
                onValueChange = { scrub = it; onUse() },
                onValueChangeFinished = { if (scrub >= 0) player.seekTo(scrub.toDouble()); scrub = -1f },
                valueRange = 0f..duration,
            )
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                FocusButton("−10", primary = false) { player.seekBy(-10) }
                FocusButton(if (player.paused) "▶" else "❚❚", Modifier.focusRequester(playButton)) { player.togglePause() }
                FocusButton("+30", primary = false) { player.seekBy(30) }
                Text(
                    "${formatTime(player.position.toLong())} / ${formatTime(player.duration.toLong())}",
                    Modifier.weight(1f), color = Color.White,
                )
                FocusButton(stringResource(R.string.audio), primary = false) { onMenu("audio") }
                FocusButton(stringResource(R.string.subtitles), primary = false) { onMenu("sub") }
                FocusButton("✕", primary = false, onClick = onExit)
            }
        }
    }
}

@Composable
private fun TrackMenu(player: MpvPlayer, type: String, onClose: () -> Unit) {
    AlertDialog(
        onDismissRequest = onClose,
        confirmButton = { FocusButton(stringResource(R.string.done), onClick = onClose) },
        title = { Text(stringResource(if (type == "audio") R.string.audio else R.string.subtitles)) },
        text = {
            val tracks = player.tracks.filter { it.type == type }
            LazyColumn(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                if (type == "sub") item {
                    FocusButton(stringResource(R.string.off), primary = tracks.none { it.selected }) {
                        player.select(type, null)
                        onClose()
                    }
                }
                items(tracks) { t ->
                    FocusButton(t.label, primary = t.selected) {
                        player.select(type, t.id)
                        onClose()
                    }
                }
            }
        },
    )
}
