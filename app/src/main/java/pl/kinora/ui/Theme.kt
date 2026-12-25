package pl.kinora.ui

import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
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
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

val Night = Color(0xFF0B1217)
val Panel = Color(0xFF17242D)
val Accent = Color(0xFF4DB6AC)
val AccentLight = Color(0xFF7FD6C9)
val AccentDeep = Color(0xFF1D5F74)
val Line = Color(0x4D8FB8C0)
val Muted = Color(0xFFA7BAC2)
val AccentBrush = Brush.linearGradient(listOf(Color(0xFF23867F), Color(0xFF1D5F74)))
val Pill = RoundedCornerShape(50)
val Card = RoundedCornerShape(14.dp)

/** Podświetlenie dla pilota: powiększenie i jasna ramka. Musi stać przed clickable. */
fun Modifier.tvFocus(shape: Shape = Card): Modifier = composed {
    var focused by remember { mutableStateOf(false) }
    val scale by animateFloatAsState(if (focused) 1.06f else 1f, label = "focus")
    onFocusChanged { focused = it.hasFocus }
        .scale(scale)
        .border(BorderStroke(2.dp, if (focused) Color.White else Color.Transparent), shape)
}

/** Daje fokus po pojawieniu się, żeby pilot miał od czego zacząć. */
fun Modifier.initialFocus(enabled: Boolean = true): Modifier = composed {
    val requester = remember { FocusRequester() }
    LaunchedEffect(Unit) { if (enabled) runCatching { requester.requestFocus() } }
    focusRequester(requester)
}

@Composable
fun FocusButton(
    text: String,
    modifier: Modifier = Modifier,
    primary: Boolean = true,
    icon: ImageVector? = null,
    onClick: () -> Unit,
) {
    Row(
        modifier.tvFocus(Pill).clip(Pill)
            .then(if (primary) Modifier.background(AccentBrush) else Modifier.background(Color(0x9917242D)))
            .border(1.dp, if (primary) AccentLight else Line, Pill)
            .clickable(onClick = onClick).height(48.dp).padding(horizontal = 22.dp),
        Arrangement.Center, Alignment.CenterVertically,
    ) {
        if (icon != null) Icon(icon, null, Modifier.padding(end = 8.dp).size(20.dp), tint = Color.White)
        Text(text, color = Color.White, fontWeight = FontWeight.SemiBold, fontSize = 15.sp, maxLines = 1)
    }
}

@Composable
fun RoundButton(icon: ImageVector, label: String, modifier: Modifier = Modifier, size: Dp = 46.dp, tint: Color = Color.White, onClick: () -> Unit) {
    Box(
        modifier.tvFocus(CircleShape).size(size).clip(CircleShape).background(Color(0x6617242D))
            .clickable(onClick = onClick),
        Alignment.Center,
    ) { Icon(icon, label, Modifier.size(size * 0.55f), tint = tint) }
}

/** Litera K z trzech płaszczyzn. */
@Composable
fun LogoMark(modifier: Modifier) {
    Canvas(modifier) {
        fun shape(brush: Brush, vararg p: Pair<Float, Float>) {
            val path = Path()
            p.forEachIndexed { i, (x, y) ->
                if (i == 0) path.moveTo(x * size.width, y * size.height) else path.lineTo(x * size.width, y * size.height)
            }
            path.close()
            drawPath(path, brush)
        }
        shape(AccentBrush, 0.18f to 0f, 0.42f to 0f, 0.22f to 1f, 0f to 1f)
        shape(Brush.linearGradient(listOf(AccentLight, Accent)), 0.68f to 0f, 1f to 0f, 0.55f to 0.5f, 0.3f to 0.55f)
        shape(Brush.linearGradient(listOf(Accent, AccentDeep)), 0.3f to 0.55f, 0.55f to 0.48f, 0.9f to 1f, 0.58f to 1f)
    }
}

/** Nocne niebo z zorzą i górami, rysowane w kodzie. */
@Composable
fun Aurora(modifier: Modifier) {
    Canvas(modifier) {
        val w = size.width
        val h = size.height
        drawRect(Night)
        fun glow(color: Color, x: Float, y: Float, r: Float) = drawCircle(
            Brush.radialGradient(listOf(color, Color.Transparent), Offset(w * x, h * y), w * r), w * r, Offset(w * x, h * y),
        )
        glow(Color(0x662FA89A), 0.3f, 0.04f, 0.6f)
        glow(Color(0x77245A7A), 0.85f, 0.14f, 0.8f)
        glow(Color(0x44367F8C), 0.1f, 0.3f, 0.7f)
        fun ridge(color: Color, base: Float, peaks: List<Float>) {
            val path = Path().apply {
                moveTo(0f, h * base)
                peaks.forEachIndexed { i, p -> lineTo(w * (i + 1) / (peaks.size + 1), h * p) }
                lineTo(w, h * base)
                lineTo(w, h * (base + 0.12f))
                lineTo(0f, h * (base + 0.12f))
                close()
            }
            drawPath(path, Brush.verticalGradient(listOf(color, Night), h * (base - 0.12f), h * (base + 0.12f)))
        }
        ridge(Color(0xFF1C3D4A), 0.36f, listOf(0.28f, 0.33f, 0.25f, 0.34f, 0.29f, 0.32f, 0.27f))
        ridge(Color(0xFF132B35), 0.40f, listOf(0.36f, 0.31f, 0.38f, 0.34f, 0.39f))
    }
}
