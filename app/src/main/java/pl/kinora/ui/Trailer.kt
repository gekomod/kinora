package pl.kinora.ui

import android.annotation.SuppressLint
import android.content.Intent
import android.net.Uri
import android.util.Log
import android.view.ViewGroup
import android.webkit.ConsoleMessage
import android.webkit.WebResourceError
import android.webkit.WebChromeClient
import android.webkit.WebResourceRequest
import android.webkit.WebView
import android.webkit.WebViewClient
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.systemBarsPadding
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.ArrowBack
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import pl.kinora.BuildConfig
import pl.kinora.R

/** Zwiastun w oficjalnym odtwarzaczu osadzonym YouTube. */
@SuppressLint("SetJavaScriptEnabled")
@Composable
fun TrailerScreen(videoId: String, onExit: () -> Unit) {
    val context = LocalContext.current
    NoScreensaver()
    Column(Modifier.fillMaxSize().background(Color.Black).systemBarsPadding().testTag("trailer")) {
        Row(Modifier.fillMaxWidth().padding(12.dp), Arrangement.SpaceBetween, Alignment.CenterVertically) {
            RoundButton(Icons.AutoMirrored.Rounded.ArrowBack, stringResource(R.string.back), Modifier.initialFocus(), onClick = onExit)
            // Niektóre filmy nie pozwalają na osadzanie, wtedy zostaje aplikacja YouTube.
            FocusButton(stringResource(R.string.open_youtube), primary = false) {
                runCatching { context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("https://www.youtube.com/watch?v=$videoId"))) }
            }
        }
        Box(Modifier.weight(1f).fillMaxWidth(), Alignment.Center) {
            AndroidView(
                factory = {
                    WebView(it).apply {
                        // Bez tego WebView w Compose liczy wysokość 100% jako zero.
                        layoutParams = ViewGroup.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT)
                        setBackgroundColor(android.graphics.Color.BLACK)
                        settings.javaScriptEnabled = true
                        settings.domStorageEnabled = true
                        settings.mediaPlaybackRequiresUserGesture = false
                        webChromeClient = object : WebChromeClient() {
                            override fun onConsoleMessage(message: ConsoleMessage): Boolean {
                                if (BuildConfig.DEBUG) Log.d("KinoraTrailer", "console: ${message.message()}")
                                return true
                            }
                        }
                        webViewClient = object : WebViewClient() {
                            // Nie wychodzimy z odtwarzacza na inne strony.
                            override fun onPageFinished(view: WebView, url: String) {
                                if (BuildConfig.DEBUG) Log.d("KinoraTrailer", "page ${view.width}x${view.height} content=${view.contentHeight}")
                            }
                            override fun onReceivedError(view: WebView, request: WebResourceRequest, error: WebResourceError) {
                                if (BuildConfig.DEBUG) Log.d("KinoraTrailer", "error ${request.url.host}: ${error.description}")
                            }
                            override fun shouldOverrideUrlLoading(view: WebView, request: WebResourceRequest) = request.isForMainFrame
                        }
                        val html = """<html style="height:100%"><body style="margin:0;height:100%;background:#000">
                            <iframe width="100%" height="100%" frameborder="0" allow="autoplay; encrypted-media"
                            src="https://www.youtube-nocookie.com/embed/$videoId?autoplay=1&playsinline=1&rel=0"></iframe>
                            </body></html>"""
                        // Adres bazowy daje odtwarzaczowi wymagany nagłówek Referer.
                        loadDataWithBaseURL("https://pl.kinora", html, "text/html", "utf-8", null)
                    }
                },
                modifier = Modifier.fillMaxSize(),
                onRelease = { it.destroy() },
            )
        }
    }
}
