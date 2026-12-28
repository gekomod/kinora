package pl.kinora.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.input.key.Key
import androidx.compose.ui.input.key.KeyEventType
import androidx.compose.ui.input.key.key
import androidx.compose.ui.input.key.onPreviewKeyEvent
import androidx.compose.ui.input.key.type
import androidx.compose.ui.input.key.utf16CodePoint
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.ui.window.Dialog
import pl.kinora.R
import pl.kinora.data.Profile
import pl.kinora.data.pinMatches
import pl.kinora.data.withPin

private const val LENGTH = 4

/**
 * Własna klawiatura cyfrowa, żeby działała palcem i pilotem.
 * [onEntered] zwraca false, gdy PIN jest błędny.
 */
@Composable
fun PinDialog(title: String, onDismiss: () -> Unit, onForgot: (() -> Unit)? = null, onEntered: (String) -> Boolean) {
    var digits by remember(title) { mutableStateOf("") }
    var wrong by remember(title) { mutableStateOf(false) }
    fun press(c: Char) {
        wrong = false
        digits += c
        if (digits.length == LENGTH) {
            val entered = digits
            digits = ""
            wrong = !onEntered(entered)
        }
    }
    Dialog(onDismissRequest = onDismiss) {
        Column(
            Modifier.noKeyboard().clip(Card).background(Panel).border(1.dp, Line, Card).verticalScroll(rememberScrollState()).padding(20.dp)
                .testTag("pin")
                // Cyfry z pilota lub klawiatury.
                .onPreviewKeyEvent {
                    val c = it.utf16CodePoint.toChar()
                    if (it.type == KeyEventType.KeyDown && c in '0'..'9') { press(c); true }
                    else if (it.type == KeyEventType.KeyDown && it.key == Key.Backspace) { digits = digits.dropLast(1); true }
                    else false
                },
            Arrangement.spacedBy(10.dp), Alignment.CenterHorizontally,
        ) {
            Text(title, fontSize = 17.sp, fontWeight = FontWeight.Bold, textAlign = TextAlign.Center)
            Row(Modifier.padding(vertical = 6.dp), Arrangement.spacedBy(14.dp)) {
                repeat(LENGTH) {
                    Box(Modifier.size(14.dp).clip(CircleShape).border(1.5.dp, AccentLight, CircleShape).background(if (it < digits.length) AccentLight else Color.Transparent))
                }
            }
            if (wrong) Text(stringResource(R.string.pin_wrong), color = Color(0xFFFF8A80), fontSize = 13.sp)
            listOf("123", "456", "789", " 0<").forEach { row ->
                Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                    row.forEach { c ->
                        if (c == ' ') Box(Modifier.size(60.dp))
                        else Box(
                            Modifier.tvFocus(CircleShape).then(if (c == '1') Modifier.initialFocus() else Modifier)
                                .size(60.dp).clip(CircleShape).background(Night)
                                .clickable { if (c == '<') digits = digits.dropLast(1) else press(c) },
                            Alignment.Center,
                        ) { Text(if (c == '<') "⌫" else c.toString(), fontSize = 22.sp) }
                    }
                }
            }
            if (onForgot != null) FocusButton(stringResource(R.string.pin_forgot), primary = false, onClick = onForgot)
        }
    }
}

/** Ustawienie, zmiana i usunięcie PIN-u bieżącego profilu. */
@Composable
fun PinSettings(profile: Profile, onChange: (Profile) -> Unit) {
    // Kroki: „check” (obecny PIN), „new”, „repeat”.
    var step by remember { mutableStateOf<String?>(null) }
    var removing by remember { mutableStateOf(false) }
    var first by remember { mutableStateOf("") }

    Text(stringResource(R.string.pin_kids_hint), fontSize = 12.sp, color = Muted)
    FocusButton(stringResource(if (profile.pin == null) R.string.pin_set else R.string.pin_change), primary = false) {
        removing = false
        step = if (profile.pin == null) "new" else "check"
    }
    if (profile.pin != null) FocusButton(stringResource(R.string.pin_remove), primary = false) {
        removing = true
        step = "check"
    }

    val current = step ?: return
    val title = when (current) {
        "check" -> R.string.pin_current
        "new" -> R.string.pin_new
        else -> R.string.pin_repeat
    }
    PinDialog(stringResource(title), onDismiss = { step = null }) { entered ->
        when (current) {
            "check" -> profile.pinMatches(entered).also { ok ->
                if (ok && removing) { onChange(profile.withPin(null)); step = null }
                else if (ok) step = "new"
            }
            "new" -> { first = entered; step = "repeat"; true }
            else -> (entered == first).also { same -> if (same) { onChange(profile.withPin(entered)); step = null } }
        }
    }
}
