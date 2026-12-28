package pl.kinora.ui

import android.app.Activity
import android.content.Context
import android.content.pm.PackageManager
import android.os.Handler
import android.os.Looper
import android.os.SystemClock
import android.view.KeyEvent
import android.view.MotionEvent
import androidx.activity.compose.BackHandler
import androidx.compose.animation.Crossfade
import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Shadow
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.view.ViewCompat
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import coil.compose.AsyncImage
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import kotlinx.coroutines.delay
import pl.kinora.data.IdleClock
import pl.kinora.data.Item
import pl.kinora.data.Jellyfin
import pl.kinora.data.Settings

private const val KEEP_AWAKE_MS = 30 * 60_000L
private const val SLIDE_MS = 12_000

/** Stan wygaszacza. Aktywność przekazuje tu każde dotknięcie i przycisk. */
object Saver {
    var delayMs = 2 * 60_000L
    private val clock = IdleClock { SystemClock.elapsedRealtime() }
    private val handler = Handler(Looper.getMainLooper())
    private var resumed = false
    private var swallowKey = 0
    private var swallowTouch = false

    var visible by mutableStateOf(false)
        private set
    /** Przez pół godziny od ostatniego ruchu telefon nie gasi ekranu, żeby wygaszacz było widać. */
    var awake by mutableStateOf(true)
        private set
    var enabled by mutableStateOf(true)
        private set

    private val check: Runnable = Runnable { arm() }
    private val sleep = Runnable { awake = false }

    fun start(context: Context) {
        enabled = Settings(context).saver
        resumed = true
        activity()
    }

    fun stop() {
        resumed = false
        visible = false
        handler.removeCallbacks(check)
        handler.removeCallbacks(sleep)
    }

    fun enable(context: Context, on: Boolean) {
        Settings(context).saver = on
        enabled = on
        activity()
    }

    fun hold() {
        clock.hold()
        visible = false
        arm()
    }

    fun release() {
        clock.release()
        activity()
    }

    fun activity() {
        clock.touch()
        visible = false
        awake = true
        handler.removeCallbacks(sleep)
        handler.postDelayed(sleep, KEEP_AWAKE_MS)
        arm()
    }

    private fun arm() {
        handler.removeCallbacks(check)
        if (!resumed || !enabled) return
        val left = clock.remaining(delayMs) ?: return
        if (left == 0L) visible = true else handler.postDelayed(check, left)
    }

    /** True: ten przycisk tylko zamknął wygaszacz i nie idzie dalej. */
    fun onKey(event: KeyEvent): Boolean {
        if (event.keyCode == swallowKey) {
            if (event.action == KeyEvent.ACTION_UP) swallowKey = 0
            return true
        }
        val swallow = visible && event.action == KeyEvent.ACTION_DOWN &&
            event.keyCode != KeyEvent.KEYCODE_VOLUME_UP && event.keyCode != KeyEvent.KEYCODE_VOLUME_DOWN
        activity()
        if (swallow) swallowKey = event.keyCode
        return swallow
    }

    /** To samo dla dotyku: cały gest, który zamknął wygaszacz, nic więcej nie klika. */
    fun onTouch(event: MotionEvent): Boolean {
        if (event.actionMasked == MotionEvent.ACTION_DOWN) swallowTouch = visible
        activity()
        return swallowTouch
    }

    /** Mysz albo pilot z kursorem. */
    fun onMotion(): Boolean {
        val swallow = visible
        activity()
        return swallow
    }
}

/** Dopóki jest na ekranie, wygaszacz się nie włączy. */
@Composable
fun NoScreensaver() {
    DisposableEffect(Unit) {
        Saver.hold()
        onDispose { Saver.release() }
    }
}

/**
 * Sterowanie paskami systemowymi. Telewizor ich nie ma, a na Androidzie 11 każde ich ukrycie
 * i pokazanie wyciąga na ekran klawiaturę z logowania, która zabiera klawisze pilota.
 */
fun systemBars(activity: Activity): WindowInsetsControllerCompat? =
    if (activity.packageManager.hasSystemFeature(PackageManager.FEATURE_LEANBACK)) null
    else WindowCompat.getInsetsController(activity.window, activity.window.decorView)

/** Tła z filmów i seriali z tytułem i zegarem. Bez profilu: samo logo i zegar. */
@Composable
fun Screensaver(api: Jellyfin?) {
    val view = LocalView.current
    val keep = Saver.enabled && Saver.awake
    DisposableEffect(keep) {
        view.keepScreenOn = keep
        onDispose { view.keepScreenOn = false }
    }
    if (!Saver.visible) return
    BackHandler { Saver.activity() }
    // Na telefonie paski systemowe zasłaniały zdjęcie i zegar. Przywracamy tylko te, które były widoczne.
    DisposableEffect(Unit) {
        val bars = (view.context as? Activity)?.let(::systemBars)
        val shown = ViewCompat.getRootWindowInsets(view)?.isVisible(WindowInsetsCompat.Type.systemBars()) != false
        bars?.hide(WindowInsetsCompat.Type.systemBars())
        onDispose { if (shown) bars?.show(WindowInsetsCompat.Type.systemBars()) }
    }

    var items by remember { mutableStateOf<List<Item>>(emptyList()) }
    var index by remember { mutableIntStateOf(0) }
    var time by remember { mutableStateOf(clockText()) }
    LaunchedEffect(api) { items = runCatching { api?.backdrops() }.getOrNull().orEmpty() }
    LaunchedEffect(Unit) {
        while (true) {
            delay(SLIDE_MS.toLong())
            index++
            time = clockText()
        }
    }
    val item = items.takeIf { it.isNotEmpty() }?.let { it[index % it.size] }

    Box(Modifier.fillMaxSize().background(Color.Black).testTag("saver")) {
        Crossfade(item, animationSpec = tween(1_500), label = "saver") { shown ->
            if (shown != null && api != null) {
                val zoom = remember { Animatable(1f) }
                LaunchedEffect(Unit) { zoom.animateTo(1.07f, tween(SLIDE_MS + 1_500, easing = LinearEasing)) }
                AsyncImage(
                    api.backdrop(shown), null,
                    Modifier.fillMaxSize().graphicsLayer { scaleX = zoom.value; scaleY = zoom.value },
                    contentScale = ContentScale.Crop,
                )
            }
        }
        // Napis wędruje po rogach, żeby nic nie świeciło stale w jednym miejscu.
        val corner = listOf(Alignment.BottomStart, Alignment.BottomEnd, Alignment.TopEnd, Alignment.TopStart)[index % 4]
        val shadow = TextStyle(shadow = Shadow(Color.Black, blurRadius = 16f))
        Column(
            Modifier.align(corner).safeDrawingPadding().padding(36.dp).widthIn(max = 480.dp),
            horizontalAlignment = if (index % 4 == 1 || index % 4 == 2) Alignment.End else Alignment.Start,
        ) {
            Text(item?.name ?: "KINORA", fontSize = 28.sp, fontWeight = FontWeight.Bold, color = Color.White, style = shadow)
            item?.year?.let { Text(it.toString(), color = Color(0xFFCFD8DC), style = shadow) }
            Text(time, fontSize = 40.sp, color = Color.White, style = shadow)
        }
    }
}

private fun clockText() = SimpleDateFormat("HH:mm", Locale.getDefault()).format(Date())
