package pl.kinora.ui

import android.app.Activity
import android.app.LocaleManager
import android.content.Context
import android.content.ContextWrapper
import android.content.res.Configuration
import android.content.res.Resources
import android.os.Build
import android.os.LocaleList
import java.util.Locale
import pl.kinora.data.Settings

/** Od Androida 13 język aplikacji pamięta system, na starszych robimy to sami. */
fun currentLanguage(context: Context): String =
    if (Build.VERSION.SDK_INT >= 33) {
        context.getSystemService(LocaleManager::class.java).applicationLocales.toLanguageTags().substringBefore('-')
    } else {
        Settings(context).language
    }

fun setLanguage(context: Context, language: String) {
    if (Build.VERSION.SDK_INT >= 33) {
        context.getSystemService(LocaleManager::class.java).applicationLocales = LocaleList.forLanguageTags(language)
    } else {
        Settings(context).language = language
        context.activity()?.let { applyLanguage(it, it.resources.configuration) }
    }
}

/**
 * Podmienia język w działającej aktywności, bez tworzenia jej od nowa (ekran by mrugnął).
 * Od Androida 13 robi to system. Wcześniej trzeba to powtórzyć po każdej zmianie konfiguracji, bo system przywraca swój język.
 */
@Suppress("DEPRECATION")
fun applyLanguage(activity: Activity, current: Configuration) {
    if (Build.VERSION.SDK_INT >= 33) return
    val chosen = Settings(activity).language
    val locale = if (chosen.isEmpty()) Resources.getSystem().configuration.locales[0] else Locale.forLanguageTag(chosen)
    Locale.setDefault(locale)
    val configuration = Configuration(current)
    configuration.setLocale(locale)
    activity.resources.updateConfiguration(configuration, activity.resources.displayMetrics)
    activity.window.decorView.dispatchConfigurationChanged(configuration)
}

/** Kontekst z wybranym językiem dla aktywności na Androidzie starszym niż 13. */
fun localized(base: Context): Context {
    if (Build.VERSION.SDK_INT >= 33) return base
    val chosen = Settings(base).language
    val system = base.resources.configuration.locales[0]
    val locale = if (chosen.isEmpty()) system else Locale.forLanguageTag(chosen)
    Locale.setDefault(locale)
    if (chosen.isEmpty()) return base
    val configuration = Configuration(base.resources.configuration)
    configuration.setLocale(locale)
    return base.createConfigurationContext(configuration)
}

internal tailrec fun Context.activity(): Activity? =
    this as? Activity ?: (this as? ContextWrapper)?.baseContext?.activity()
