package pl.kinora.ui

import android.app.LocaleManager
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.os.LocaleList
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.KeyboardArrowRight
import androidx.compose.material.icons.outlined.Info
import androidx.compose.material.icons.outlined.Language
import androidx.compose.material.icons.outlined.Lock
import androidx.compose.material.icons.outlined.People
import androidx.compose.material.icons.outlined.PlayCircle
import androidx.compose.material.icons.rounded.KeyboardArrowDown
import androidx.compose.material3.Icon
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import pl.kinora.BuildConfig
import pl.kinora.R
import pl.kinora.data.Profile
import pl.kinora.data.ProfileStore
import pl.kinora.data.Settings

@Composable
private fun Section(
    icon: ImageVector,
    title: String,
    hint: String,
    open: Boolean? = null,
    onClick: () -> Unit,
    content: @Composable () -> Unit = {},
) {
    Column(Modifier.fillMaxWidth().clip(Card).background(Color(0x9917242D)).border(1.dp, Line, Card)) {
        Row(Modifier.fillMaxWidth().tvFocus().clickable(onClick = onClick).padding(16.dp), verticalAlignment = Alignment.CenterVertically) {
            Icon(icon, null, Modifier.size(30.dp), tint = AccentLight)
            Column(Modifier.weight(1f).padding(horizontal = 16.dp)) {
                Text(title, fontWeight = FontWeight.Bold)
                Text(hint, fontSize = 12.sp, color = Muted)
            }
            Icon(if (open == true) Icons.Rounded.KeyboardArrowDown else Icons.AutoMirrored.Rounded.KeyboardArrowRight, null, tint = Muted)
        }
        if (open == true) Column(Modifier.padding(16.dp, 0.dp, 16.dp, 16.dp), Arrangement.spacedBy(10.dp)) { content() }
    }
}

/** Jeden przycisk, który po wybraniu przechodzi do kolejnej wartości (działa też pilotem). */
@Composable
private fun Cycle(label: String, options: List<Pair<String, Int>>, value: String, onChange: (String) -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        Text(label, Modifier.weight(1f), fontSize = 14.sp)
        val index = options.indexOfFirst { it.first == value }.coerceAtLeast(0)
        FocusButton(stringResource(options[index].second), primary = false) { onChange(options[(index + 1) % options.size].first) }
    }
}

@Composable
private fun Toggle(label: String, value: Boolean, onChange: (Boolean) -> Unit) {
    Row(Modifier.fillMaxWidth().tvFocus().clickable { onChange(!value) }, verticalAlignment = Alignment.CenterVertically) {
        Text(label, Modifier.weight(1f).padding(end = 8.dp), fontSize = 14.sp)
        Switch(value, null)
    }
}

@Composable
fun SettingsScreen(nav: Navigator, profile: Profile, store: ProfileStore, onProfile: (Profile) -> Unit) {
    val context = LocalContext.current
    val settings = remember { Settings(context) }
    var open by rememberSaveable { mutableStateOf<String?>(null) }
    var audio by remember { mutableStateOf(settings.audio) }
    var subtitles by remember { mutableStateOf(settings.subtitles) }
    var autoplay by remember { mutableStateOf(settings.autoplay) }
    var fill by remember { mutableStateOf(settings.fill) }
    fun flip(id: String) { open = if (open == id) null else id }

    Box(Modifier.fillMaxSize(), Alignment.TopCenter) {
        Column(
            Modifier.widthIn(max = 640.dp).fillMaxSize().statusBarsPadding().verticalScroll(rememberScrollState()).padding(16.dp),
            Arrangement.spacedBy(10.dp),
        ) {
            Row(verticalAlignment = Alignment.CenterVertically) {
                LogoMark(Modifier.size(30.dp, 25.dp))
                Text("KINORA", Modifier.padding(start = 10.dp), fontSize = 18.sp, letterSpacing = 2.sp, fontWeight = FontWeight.Bold)
            }
            Text(stringResource(R.string.settings), Modifier.padding(vertical = 8.dp), fontSize = 28.sp, fontWeight = FontWeight.Bold)

            Section(
                Icons.Outlined.People, stringResource(R.string.set_account),
                "${profile.userName}  •  ${stringResource(R.string.set_account_hint)}",
                onClick = { nav.reset(Screen.Profiles) },
            )
            // Konto bez „zapamiętaj mnie” nie jest zapisane, więc nie ma czego blokować.
            if (remember(profile) { store.all().any { it.userId == profile.userId && it.server == profile.server } }) {
                Section(
                    Icons.Outlined.Lock, stringResource(R.string.pin_title),
                    stringResource(if (profile.pin == null) R.string.pin_off else R.string.pin_on),
                    open = open == "pin", onClick = { flip("pin") },
                ) { PinSettings(profile) { store.update(it); onProfile(it) } }
            }
            Section(
                Icons.Outlined.PlayCircle, stringResource(R.string.set_playback), stringResource(R.string.set_playback_hint),
                open = open == "playback", onClick = { flip("playback") },
            ) {
                val languages = listOf("" to R.string.lang_default, "pl" to R.string.lang_pl, "en" to R.string.lang_en)
                Cycle(stringResource(R.string.audio_language), languages, audio) { audio = it; settings.audio = it }
                Cycle(stringResource(R.string.subtitle_language), languages + ("no" to R.string.subs_off), subtitles) {
                    subtitles = it
                    settings.subtitles = it
                }
                Toggle(stringResource(R.string.autoplay), autoplay) { autoplay = it; settings.autoplay = it }
                Toggle(stringResource(R.string.fill_screen), fill) { fill = it; settings.fill = it }
            }
            // Wybór języka dla jednej aplikacji jest w Androidzie od wersji 13.
            if (Build.VERSION.SDK_INT >= 33) {
                val locales = context.getSystemService(LocaleManager::class.java)
                Section(
                    Icons.Outlined.Language, stringResource(R.string.set_language), stringResource(R.string.set_language_hint),
                    open = open == "language", onClick = { flip("language") },
                ) {
                    val current = locales.applicationLocales.toLanguageTags().substringBefore('-')
                    Cycle(
                        stringResource(R.string.set_language),
                        listOf("" to R.string.lang_system, "pl" to R.string.lang_pl, "en" to R.string.lang_en), current,
                    ) { locales.applicationLocales = LocaleList.forLanguageTags(it) }
                }
            }
            Section(
                Icons.Outlined.Info, stringResource(R.string.set_about), stringResource(R.string.version, BuildConfig.VERSION_NAME),
                open = open == "about", onClick = { flip("about") },
            ) {
                FocusButton(stringResource(R.string.releases), primary = false) {
                    runCatching { context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("https://github.com/gekomod/kinora/releases/latest"))) }
                }
                Text("GPL-3.0 • mpv + FFmpeg", color = Muted, fontSize = 12.sp)
            }
        }
    }
}
