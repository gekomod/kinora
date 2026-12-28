package pl.kinora

import android.content.Context
import android.content.res.Configuration
import android.os.Bundle
import android.view.KeyEvent
import android.view.MotionEvent
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import pl.kinora.ui.AppState
import pl.kinora.ui.KinoraApp
import pl.kinora.ui.Saver
import pl.kinora.ui.applyLanguage
import pl.kinora.ui.localized

class MainActivity : ComponentActivity() {
    private val state: AppState by viewModels()

    override fun attachBaseContext(newBase: Context) = super.attachBaseContext(localized(newBase))

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent { KinoraApp(state) }
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        applyLanguage(this, newConfig)
    }

    override fun onResume() {
        super.onResume()
        Saver.start(this)
    }

    override fun onPause() {
        Saver.stop()
        super.onPause()
    }

    override fun dispatchKeyEvent(event: KeyEvent) = Saver.onKey(event) || super.dispatchKeyEvent(event)

    override fun dispatchTouchEvent(event: MotionEvent) = Saver.onTouch(event) || super.dispatchTouchEvent(event)

    override fun dispatchGenericMotionEvent(event: MotionEvent) = Saver.onMotion() || super.dispatchGenericMotionEvent(event)
}
