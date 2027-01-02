package pl.kinora.player

import android.app.Activity
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.gestures.awaitEachGesture
import androidx.compose.foundation.gestures.awaitFirstDown
import androidx.compose.foundation.layout.Spacer
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.ArrowBack
import androidx.compose.material.icons.automirrored.rounded.VolumeUp
import androidx.compose.material.icons.outlined.AspectRatio
import androidx.compose.material.icons.outlined.LightMode
import androidx.compose.material.icons.outlined.Lock
import androidx.compose.material.icons.outlined.LockOpen
import androidx.compose.material.icons.outlined.Search
import androidx.compose.material.icons.outlined.Subtitles
import androidx.compose.material.icons.outlined.Tune
import androidx.compose.material.icons.rounded.Forward10
import androidx.compose.material.icons.rounded.Pause
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.Replay10
import androidx.compose.material.icons.rounded.SkipNext
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.input.InputMode
import androidx.compose.ui.input.key.onKeyEvent
import androidx.compose.ui.layout.layout
import androidx.compose.ui.platform.LocalInputModeManager
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Constraints
import androidx.compose.ui.unit.sp
import pl.kinora.ui.AccentLight
import pl.kinora.ui.RoundButton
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
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.derivedStateOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.runtime.withFrameNanos
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.BiasAlignment
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.onPreviewKeyEvent
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalConfiguration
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
import java.io.File
import kotlin.coroutines.cancellation.CancellationException
import kotlin.math.abs
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.async
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.drop
import kotlinx.coroutines.launch
import pl.kinora.R
import pl.kinora.data.Intro
import pl.kinora.data.Item
import pl.kinora.data.Jellyfin
import pl.kinora.data.MediaSource
import pl.kinora.data.MediaStream
import pl.kinora.data.OldBravia
import pl.kinora.data.Settings
import pl.kinora.data.StutterMeter
import pl.kinora.data.after
import pl.kinora.data.firstAudio
import pl.kinora.data.firstSubtitle
import pl.kinora.data.TICKS_PER_SECOND
import pl.kinora.data.formatTime
import pl.kinora.data.lowerWidth
import pl.kinora.data.startWidth
import pl.kinora.ui.FocusButton
import pl.kinora.ui.Load
import pl.kinora.ui.NoScreensaver
import pl.kinora.ui.initialFocus
import pl.kinora.ui.noKeyboard

/** Raporty nie mogą zostać anulowane razem z ekranem odtwarzacza. */
private val reportScope = CoroutineScope(SupervisorJob() + Dispatchers.Main)

@Composable
fun PlayerScreen(api: Jellyfin, itemId: String, fromStart: Boolean, onExit: () -> Unit, onNext: (String) -> Unit) {
    BackHandler { onExit() }
    Box(Modifier.fillMaxSize().background(Color.Black)) {
        Load(itemId, { api.item(itemId) }, onExit) { item ->
            val source = item.mediaSources.firstOrNull()
            if (source == null) Failure(onExit) else Watch(api, item, source, fromStart, onExit, onNext)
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

/** Co i od którego miejsca odtwarzamy. [width] null: oryginalny plik. [fixed]: bez dalszego obniżania jakości. */
private class Plan(val start: Double, val width: Int?, val audio: Int?, val fixed: Boolean = false)

/** Zwykle oryginalny plik. Na starej Sony Bravia za duży albo klatkujący film przerabia serwer. */
@Composable
private fun Watch(api: Jellyfin, item: Item, source: MediaSource, fromStart: Boolean, onExit: () -> Unit, onNext: (String) -> Unit) {
    val context = LocalContext.current
    val settings = remember { Settings(context) }
    val appLanguage = LocalConfiguration.current.locales[0].language
    val video = source.streams.firstOrNull { it.type == "Video" }
    val preferred = remember { firstAudio(source.streams, settings.audio, appLanguage) }
    var plan by remember {
        val start = if (fromStart) 0.0 else (item.resumeTicks / TICKS_PER_SECOND).toDouble()
        mutableStateOf(Plan(start, if (OldBravia.here) startWidth(settings.quality, settings.autoWidth, video) else null, preferred))
    }
    ImmersiveLandscape()
    key(plan) {
        val current = plan
        var prepared by remember { mutableStateOf<Jellyfin.Transcode?>(null) }
        // Serwer odmówił albo jego strumień nie działa: lepszy klatkujący oryginał niż nic.
        fun original(at: Double) { plan = Plan(at, null, preferred, fixed = true) }
        if (current.width != null && prepared == null) {
            NoScreensaver()
            LaunchedEffect(Unit) {
                val answer = try {
                    api.transcode(item.id, source.id, current.width, current.audio)
                } catch (e: CancellationException) {
                    throw e
                } catch (e: Exception) {
                    null
                }
                if (answer == null) original(current.start) else prepared = answer
            }
            Column(Modifier.fillMaxSize(), Arrangement.Center, Alignment.CenterHorizontally) {
                CircularProgressIndicator()
                Text(stringResource(R.string.preparing), Modifier.padding(16.dp), color = Color.White)
            }
        } else {
            val lower = if (OldBravia.here && settings.quality.isEmpty() && !current.fixed) lowerWidth(current.width, video) else null
            Playback(
                api, item, source, current, prepared, onExit, onNext,
                onStutter = lower?.let { width -> { at ->
                    settings.autoWidth = width
                    plan = Plan(at, width, current.audio)
                } },
                onAudio = { index, at -> plan = Plan(at, current.width, index, current.fixed) },
                onBroken = { original(current.start) },
            )
        }
    }
}

@Composable
private fun Playback(
    api: Jellyfin, item: Item, source: MediaSource, plan: Plan, prepared: Jellyfin.Transcode?, onExit: () -> Unit, onNext: (String) -> Unit,
    onStutter: ((Double) -> Unit)?, onAudio: (Int, Double) -> Unit, onBroken: () -> Unit,
) {
    val sourceId = source.id
    val context = LocalContext.current
    val settings = remember { Settings(context) }
    val scope = rememberCoroutineScope()
    val appLanguage = LocalConfiguration.current.locales[0].language
    val player = remember {
        // Z przerobionym filmem napisy dochodzą osobno, niżej.
        val external = if (prepared != null) emptyList() else source.streams
            .filter { it.type == "Subtitle" && it.isExternal }
            .map { api.subtitleUrl(item.id, sourceId, it) to (it.title ?: it.language ?: "sub") }
        runCatching {
            MpvPlayer(
                context.applicationContext, prepared?.url ?: api.streamUrl(item.id, sourceId), api.playerAuthorization(),
                plan.start, external,
                settings.playerOptions(appLanguage),
            )
        }.getOrNull()
    }
    if (player == null) {
        Failure(onExit)
        return
    }

    var failed by remember { mutableStateOf(false) }
    var controls by remember { mutableStateOf(true) }
    var activity by remember { mutableIntStateOf(0) }
    var menu by remember { mutableStateOf<String?>(null) }
    var locked by remember { mutableStateOf(false) }
    var seeks by remember { mutableIntStateOf(0) }
    var peek by remember { mutableStateOf(false) }
    LaunchedEffect(seeks) {
        if (seeks == 0) return@LaunchedEffect
        peek = true
        delay(1_500)
        peek = false
    }
    val exit by rememberUpdatedState(onExit)
    // W czasie odtwarzania (także buforowania) wygaszacza nie ma; na pauzie liczy się od nowa.
    if (!player.paused && !failed) NoScreensaver()

    fun report(kind: Jellyfin.Report) {
        // Bez załadowanego pliku nie nadpisujemy zapisanej pozycji.
        if (!player.loaded) return
        val ticks = (player.position * TICKS_PER_SECOND).toLong()
        val paused = player.paused
        reportScope.launch { runCatching { api.report(kind, item.id, sourceId, ticks, paused, prepared?.session) } }
    }

    DisposableEffect(player) {
        player.onFinished = {
            scope.launch {
                // Po odcinku uruchamiamy następny z sezonu, jeśli to włączone.
                val next = if (settings.autoplay && item.type == "Episode" && item.seriesId != null && item.seasonId != null) {
                    runCatching { api.episodes(item.seriesId, item.seasonId).after(item.id) }.getOrNull()
                } else null
                if (next != null) onNext(next.id) else exit()
            }
        }
        player.onError = { if (prepared != null && !player.loaded) onBroken() else failed = true }
        onDispose {
            report(Jellyfin.Report.STOP)
            if (prepared != null) reportScope.launch { runCatching { api.stopTranscode(prepared.session) } }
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
    if (onStutter != null) LaunchedEffect(player) {
        val meter = StutterMeter()
        var last = player.position
        while (true) {
            delay(1_000)
            val now = player.position
            val steady = player.loaded && !player.paused && !player.buffering && now - last in 0.3..2.5
            last = now
            if (meter.tick(player.drops, steady)) onStutter(now)
        }
    }
    // Napisy z pliku, których nie ma w przerobionym filmie: pierwsze od razu, reszta z menu.
    var waiting by remember { mutableStateOf(if (prepared == null) emptyList() else source.streams.filter { it.type == "Subtitle" && (it.isText || it.isExternal) }) }
    fun attach(stream: MediaStream) {
        waiting = waiting - stream
        scope.launch {
            try {
                val file = api.subtitleFile(item.id, sourceId, stream, File(context.cacheDir, "subtitles"))
                player.addSubtitle(file.path, stream.title ?: stream.language ?: "sub")
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                waiting = waiting + stream
            }
        }
    }
    LaunchedEffect(player.loaded) { if (player.loaded) firstSubtitle(waiting, settings.subtitles)?.let { attach(it) } }
    LaunchedEffect(player) { snapshotFlow { player.paused }.drop(1).collect { report(Jellyfin.Report.PROGRESS) } }
    LaunchedEffect(controls, activity, player.paused, menu) {
        if (controls && !player.paused && menu == null) {
            delay(5_000)
            controls = false
        }
    }

    val root = remember { FocusRequester() }
    val playButton = remember { FocusRequester() }
    val skipButton = remember { FocusRequester() }
    var playFocused by remember { mutableStateOf(false) }
    var anyFocus by remember { mutableStateOf(false) }
    var intro by remember { mutableStateOf<Intro?>(null) }
    LaunchedEffect(item.id) { if (item.type == "Episode") intro = api.intro(item.id) }
    val inIntro by remember { derivedStateOf { player.loaded && intro?.shownAt(player.position) == true } }
    val skip = inIntro && !locked && !failed
    fun skipIntro() { intro?.let { player.seekTo(it.end) } }
    LaunchedEffect(controls, menu) {
        if (menu == null) runCatching { if (!controls) root.requestFocus() else if (skip) skipButton.requestFocus() else playButton.requestFocus() }
    }
    // Pojawiający się przycisk bierze fokus tylko z „Play”, a znikający go oddaje.
    LaunchedEffect(skip) {
        if (!controls || menu != null) return@LaunchedEffect
        withFrameNanos {}
        runCatching { if (skip && playFocused) skipButton.requestFocus() else if (!skip && !anyFocus) playButton.requestFocus() }
    }
    BackHandler(enabled = locked) { controls = true }

    fun handleKey(key: KeyEvent): Boolean {
        if (failed || locked || key.action != KeyEvent.ACTION_DOWN) return false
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
                    KeyEvent.KEYCODE_DPAD_LEFT -> { player.seekBy(-10); seeks++ }
                    KeyEvent.KEYCODE_DPAD_RIGHT -> { player.seekBy(10); seeks++ }
                    KeyEvent.KEYCODE_DPAD_CENTER, KeyEvent.KEYCODE_ENTER -> when {
                        // Przytrzymane OK po pominięciu czołówki nie może zatrzymać filmu.
                        key.repeatCount > 0 -> Unit
                        skip -> skipIntro()
                        else -> { player.togglePause(); controls = true }
                    }
                    KeyEvent.KEYCODE_DPAD_UP, KeyEvent.KEYCODE_DPAD_DOWN -> controls = true
                    else -> return false
                }
            }
        }
        return true
    }

    Box(Modifier.fillMaxSize().onFocusChanged { anyFocus = it.hasFocus }.onPreviewKeyEvent { handleKey(it.nativeKeyEvent) }.focusRequester(root).focusable()) {
        AndroidView({ SurfaceView(it).apply { holder.addCallback(player) } }, Modifier.fillMaxSize())
        Box(
            Modifier.fillMaxSize().testTag("video")
                .pointerInput(locked) {
                    detectTapGestures(
                        onTap = { controls = !controls },
                        onDoubleTap = { if (!locked) player.seekBy(if (it.x < size.width / 2) -10 else 10) },
                    )
                }
                .pointerInput(locked) { if (!locked) gestures(context as Activity, player) },
        )
        if (player.buffering) CircularProgressIndicator(Modifier.align(Alignment.Center))
        if (peek && !controls) {
            Text(
                "${formatTime(player.position.toLong())} / ${formatTime(player.duration.toLong())}",
                Modifier.align(Alignment.BottomCenter).padding(32.dp).background(Color(0xAA000000)).padding(16.dp, 8.dp),
                color = Color.White, fontSize = 18.sp,
            )
        }
        if (controls && !locked) {
            Controls(api, item, player, Modifier.onFocusChanged { playFocused = it.hasFocus }.focusRequester(playButton), onMenu = { menu = it }, onLock = { locked = true }, onExit = onExit, onUse = { activity++ })
        }
        if (skip) {
            FocusButton(
                stringResource(R.string.skip_intro),
                Modifier.align(Alignment.BottomEnd).padding(end = 32.dp, bottom = 124.dp).focusRequester(skipButton).testTag("skip"),
                icon = Icons.Rounded.SkipNext,
            ) { skipIntro() }
        }
        if (controls && locked) {
            RoundButton(Icons.Outlined.LockOpen, stringResource(R.string.lock), Modifier.align(Alignment.BottomStart).padding(24.dp).initialFocus(), size = 56.dp) {
                locked = false
            }
        }
        if (failed) Failure(onExit)
    }

    menu?.let { type ->
        if (type == "search") {
            SubtitleSearch(
                find = { api.findSubtitles(item.id, it) },
                // Zakres odtwarzacza, nie okna: zamknięcie listy nie przerywa pobierania.
                download = { found ->
                    scope.async {
                        runCatching {
                            val added = api.addSubtitle(item.id, sourceId, found.id)
                            if (added != null) player.addSubtitle(api.subtitleUrl(item.id, sourceId, added), added.title ?: added.language ?: found.name)
                            added != null
                        }
                    }
                },
                onClose = { menu = null },
            )
        } else {
            val sounds = source.streams.filter { it.type == "Audio" }
            val own = prepared == null || type != "audio"
            val extra = when {
                prepared == null -> emptyList()
                type == "sub" -> waiting.map { Choice(it.title ?: it.language ?: "sub", false) { attach(it) } }
                else -> {
                    val playing = sounds.firstOrNull { it.index == plan.audio } ?: sounds.firstOrNull { it.isDefault } ?: sounds.firstOrNull()
                    sounds.map { Choice(it.title ?: it.language ?: "#${it.index}", it == playing) { if (it != playing) onAudio(it.index, player.position) } }
                }
            }
            TrackMenu(player, type, own, extra, onSearch = { menu = "search" }) { menu = null }
        }
    }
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

/** Własny pasek: dotknięcie lub przeciągnięcie przewija, pilot skacze o 10 s. */
@Composable
private fun SeekBar(player: MpvPlayer, onUse: () -> Unit) {
    var scrub by remember { mutableFloatStateOf(-1f) }
    var focused by remember { mutableStateOf(false) }
    val duration = player.duration.toFloat().coerceAtLeast(1f)
    val fraction = if (scrub >= 0) scrub else (player.position.toFloat() / duration).coerceIn(0f, 1f)
    Row(verticalAlignment = Alignment.CenterVertically) {
        Text(formatTime((fraction * player.duration).toLong()), color = Color.White, fontSize = 13.sp)
        Canvas(
            Modifier.weight(1f).height(36.dp).padding(horizontal = 14.dp).testTag("seek")
                .onFocusChanged { focused = it.isFocused }
                .onKeyEvent {
                    if (it.nativeKeyEvent.action != KeyEvent.ACTION_DOWN) return@onKeyEvent false
                    val step = when (it.nativeKeyEvent.keyCode) {
                        KeyEvent.KEYCODE_DPAD_LEFT -> -10
                        KeyEvent.KEYCODE_DPAD_RIGHT -> 10
                        else -> return@onKeyEvent false
                    }
                    player.seekBy(step)
                    onUse()
                    true
                }
                .focusable()
                .pointerInput(player) {
                    awaitEachGesture {
                        val down = awaitFirstDown()
                        down.consume()
                        scrub = (down.position.x / size.width).coerceIn(0f, 1f)
                        var cancelled = false
                        while (true) {
                            val change = awaitPointerEvent().changes.firstOrNull { it.id == down.id }
                            if (change == null) { cancelled = true; break }
                            if (!change.pressed) break
                            change.consume()
                            scrub = (change.position.x / size.width).coerceIn(0f, 1f)
                            onUse()
                        }
                        if (!cancelled) player.seekTo(scrub * player.duration)
                        scrub = -1f
                        onUse()
                    }
                },
        ) {
            val y = center.y
            val x = size.width * fraction
            drawLine(Color(0x66FFFFFF), Offset(0f, y), Offset(size.width, y), 4.dp.toPx(), StrokeCap.Round)
            drawLine(AccentLight, Offset(0f, y), Offset(x, y), 4.dp.toPx(), StrokeCap.Round)
            drawCircle(Color.White, (if (focused || scrub >= 0) 11 else 7).dp.toPx(), Offset(x, y))
        }
        Text(formatTime(player.duration.toLong()), color = Color.White, fontSize = 13.sp)
    }
}

/** Pod przyciskiem wybranym pilotem pokazuje, do czego służy. [side]: 0 podpis od lewej krawędzi przycisku, 0.5 na środku, 1 do prawej. */
@Composable
private fun Named(label: String, side: Float = 0.5f, button: @Composable (Modifier) -> Unit) {
    var focused by remember { mutableStateOf(false) }
    Box {
        button(Modifier.onFocusChanged { focused = it.hasFocus })
        if (focused) Text(
            label,
            Modifier.align(BiasAlignment(side * 2 - 1, 1f))
                // Podpis nie zajmuje miejsca, więc nie rozsuwa przycisków.
                .layout { text, _ ->
                    val placed = text.measure(Constraints())
                    layout(0, 0) { placed.place((-placed.width * side).toInt(), 4.dp.roundToPx()) }
                }
                // Czytnik ekranu zna już nazwę z ikony.
                .clearAndSetSemantics { testTag = "hint" },
            color = Color.White, fontSize = 13.sp, maxLines = 1,
        )
    }
}

@Composable
private fun Controls(
    api: Jellyfin,
    item: Item,
    player: MpvPlayer,
    playButton: Modifier,
    onMenu: (String) -> Unit,
    onLock: () -> Unit,
    onExit: () -> Unit,
    onUse: () -> Unit,
) {
    val activity = LocalContext.current as Activity
    val audio = activity.getSystemService(Context.AUDIO_SERVICE) as AudioManager
    var fill by remember { mutableStateOf(false) }
    // Miejsce na podpisy pod dolnym rzędem; przy dotyku ich nie ma.
    val hints = if (LocalInputModeManager.current.inputMode == InputMode.Keyboard) 20.dp else 0.dp
    Box(
        Modifier.fillMaxSize()
            .background(Brush.verticalGradient(0f to Color(0xCC000000), .3f to Color.Transparent, .65f to Color.Transparent, 1f to Color(0xEE000000)))
            .padding(24.dp, 16.dp),
    ) {
        Row(Modifier.align(Alignment.TopStart), verticalAlignment = Alignment.CenterVertically) {
            Named(stringResource(R.string.back), 0f) { RoundButton(Icons.AutoMirrored.Rounded.ArrowBack, stringResource(R.string.back), it, onClick = onExit) }
            Column(Modifier.padding(start = 14.dp)) {
                val logo = api.logo(item)
                if (logo != null) AsyncImage(logo, item.name, Modifier.height(56.dp).widthIn(max = 240.dp), alignment = Alignment.CenterStart)
                else Text(item.seriesName ?: item.name, fontSize = 20.sp, fontWeight = FontWeight.Bold, color = Color.White)
                if (item.type == "Episode") Text(item.label, color = Color.White, fontSize = 13.sp)
            }
        }
        Row(Modifier.align(Alignment.Center), Arrangement.spacedBy(40.dp), Alignment.CenterVertically) {
            RoundButton(Icons.Rounded.Replay10, "-10 s", size = 56.dp) { player.seekBy(-10); onUse() }
            RoundButton(
                if (player.paused) Icons.Rounded.PlayArrow else Icons.Rounded.Pause, "Play",
                playButton.testTag("playpause"), size = 76.dp,
            ) { player.togglePause(); onUse() }
            RoundButton(Icons.Rounded.Forward10, "+10 s", size = 56.dp) { player.seekBy(10); onUse() }
        }
        Column(Modifier.align(Alignment.BottomCenter).fillMaxWidth().padding(bottom = hints)) {
            SeekBar(player, onUse)
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                Named(stringResource(R.string.lock), 0f) {
                    RoundButton(Icons.Outlined.Lock, stringResource(R.string.lock), it, onClick = onLock)
                }
                Named(stringResource(R.string.brightness)) {
                    RoundButton(Icons.Outlined.LightMode, stringResource(R.string.brightness), it) {
                        onUse()
                        val window = activity.window
                        window.attributes = window.attributes.apply {
                            screenBrightness = when {
                                screenBrightness < 0 -> 1f
                                screenBrightness > 0.75f -> 0.25f
                                else -> screenBrightness + 0.25f
                            }
                        }
                    }
                }
                Named(stringResource(R.string.audio)) {
                    RoundButton(Icons.Outlined.Tune, stringResource(R.string.audio), it) { onMenu("audio") }
                }
                Named(stringResource(R.string.subtitles)) {
                    RoundButton(Icons.Outlined.Subtitles, stringResource(R.string.subtitles), it) { onMenu("sub") }
                }
                Named(stringResource(R.string.aspect)) {
                    RoundButton(Icons.Outlined.AspectRatio, stringResource(R.string.aspect), it) {
                        fill = !fill
                        player.fill(fill)
                        onUse()
                    }
                }
                Spacer(Modifier.weight(1f))
                Named(stringResource(R.string.volume), 1f) {
                    RoundButton(Icons.AutoMirrored.Rounded.VolumeUp, stringResource(R.string.volume), it) {
                        audio.adjustStreamVolume(AudioManager.STREAM_MUSIC, AudioManager.ADJUST_SAME, AudioManager.FLAG_SHOW_UI)
                        onUse()
                    }
                }
            }
        }
    }
}

/** Ścieżka z pliku na serwerze, której nie ma w przerobionym filmie. */
private class Choice(val label: String, val selected: Boolean, val pick: () -> Unit)

@Composable
private fun TrackMenu(player: MpvPlayer, type: String, own: Boolean, extra: List<Choice>, onSearch: () -> Unit, onClose: () -> Unit) {
    AlertDialog(
        onDismissRequest = onClose,
        modifier = Modifier.noKeyboard(),
        confirmButton = { FocusButton(stringResource(R.string.done), onClick = onClose) },
        title = { Text(stringResource(if (type == "audio") R.string.audio else R.string.subtitles)) },
        text = {
            val tracks = player.tracks.filter { own && it.type == type }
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
                items(extra) { c ->
                    FocusButton(c.label, primary = c.selected) {
                        c.pick()
                        onClose()
                    }
                }
                if (type == "sub") item {
                    FocusButton(stringResource(R.string.subs_search), primary = false, icon = Icons.Outlined.Search, onClick = onSearch)
                }
            }
        },
    )
}
