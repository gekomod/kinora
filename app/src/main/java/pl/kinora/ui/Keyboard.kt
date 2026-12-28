package pl.kinora.ui

import android.content.Context
import android.os.Build
import android.view.WindowManager
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.composed
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalSoftwareKeyboardController
import androidx.compose.ui.platform.LocalView
import kotlinx.coroutines.delay

/**
 * Do każdego pola tekstowego. Android 11 pamięta, że klawiatura była otwarta, i pokazuje ją znowu po każdej zmianie
 * atrybutów okna (początek filmu, wygaszacz), a ona zabiera klawisze pilota. Zamknięcie jej tego nie kasuje,
 * więc poza polem tekstowym okno w ogóle nie korzysta z klawiatury.
 */
fun Modifier.keyboardOnlyHere(): Modifier = if (Build.VERSION.SDK_INT != Build.VERSION_CODES.R) this else composed {
    val window = LocalContext.current.activity()?.window
    val keyboard = LocalSoftwareKeyboardController.current
    var focused by remember { mutableStateOf(false) }
    DisposableEffect(focused) {
        val here = focused  // onDispose działa już po zmianie stanu
        if (here) window?.clearFlags(WindowManager.LayoutParams.FLAG_ALT_FOCUSABLE_IM)
        onDispose { if (here) window?.addFlags(WindowManager.LayoutParams.FLAG_ALT_FOCUSABLE_IM) }
    }
    LaunchedEffect(focused) {
        if (focused) {
            // Okno musi najpierw odzyskać dostęp do klawiatury; prośba wysłana od razu przepada.
            delay(200)
            keyboard?.show()
        }
    }
    onFocusChanged { focused = it.isFocused }
}

/** Do okien dialogowych i menu: to osobne okna, a na Androidzie 11 zamknięta klawiatura zabiera klawisze także im. */
fun Modifier.noKeyboard(): Modifier = if (Build.VERSION.SDK_INT != Build.VERSION_CODES.R) this else composed {
    val root = LocalView.current.rootView
    DisposableEffect(root) {
        (root.layoutParams as? WindowManager.LayoutParams)?.let {
            it.flags = it.flags or WindowManager.LayoutParams.FLAG_ALT_FOCUSABLE_IM
            (root.context.getSystemService(Context.WINDOW_SERVICE) as WindowManager).updateViewLayout(root, it)
        }
        onDispose {}
    }
    this
}
