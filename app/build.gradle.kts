plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.plugin.compose")
    id("org.jetbrains.kotlin.plugin.serialization")
}

// -Pandroid7: osobny plik dla telewizorów z Androidem 7 (np. Sony Bravia z 2015 roku), budowany obok zwykłych.
val android7 = providers.gradleProperty("android7").isPresent
if (android7) layout.buildDirectory = file("build/android7")

android {
    namespace = "pl.kinora"
    compileSdk = 37

    defaultConfig {
        applicationId = "pl.kinora"
        minSdk = if (android7) 24 else 26
        targetSdk = 36
        versionCode = (System.getenv("GITHUB_RUN_NUMBER") ?: "1").toInt()
        versionName = "0.1.$versionCode"
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
    }

    // Stały klucz z sekretów GitHuba pozwala instalować aktualizacje bez odinstalowania.
    val keystore = System.getenv("KEYSTORE_FILE")
    if (!keystore.isNullOrEmpty()) {
        signingConfigs.getByName("debug") {
            storeFile = file(keystore)
            storePassword = System.getenv("KEYSTORE_PASSWORD")
            keyAlias = System.getenv("KEY_ALIAS")
            keyPassword = System.getenv("KEYSTORE_PASSWORD")
        }
    }

    buildFeatures {
        compose = true
        buildConfig = true
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
        // java.time jest w systemie dopiero od Androida 8.
        isCoreLibraryDesugaringEnabled = android7
    }
    // Tylko wołanie funkcji, których nie ma w Androidzie 7.
    if (android7) lint { checkOnly += "NewApi" }
    splits {
        abi {
            isEnable = true
            reset()
            // x86 tylko do testu na emulatorze.
            if (android7) include("armeabi-v7a", "x86") else include("arm64-v8a", "armeabi-v7a", "x86_64", "x86")
            isUniversalApk = !android7
        }
    }
}

dependencies {
    val composeBom = platform("androidx.compose:compose-bom:2025.12.00")
    implementation(composeBom)
    implementation("androidx.compose.ui:ui")
    implementation("androidx.compose.foundation:foundation")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.material:material-icons-extended")
    implementation("androidx.activity:activity-compose:1.12.0")
    implementation("org.jetbrains.kotlinx:kotlinx-coroutines-android:1.10.2")
    implementation("org.jetbrains.kotlinx:kotlinx-serialization-json:1.9.0")
    implementation("com.squareup.okhttp3:okhttp:4.12.0")
    implementation("io.coil-kt:coil-compose:2.7.0")
    implementation("dev.jdtech.mpv:libmpv:1.1.0")

    if (android7) add("coreLibraryDesugaring", "com.android.tools:desugar_jdk_libs:2.1.5")

    testImplementation("junit:junit:4.13.2")
    androidTestImplementation(composeBom)
    androidTestImplementation("androidx.compose.ui:ui-test-junit4")
    androidTestImplementation("androidx.test.ext:junit:1.3.0")
    androidTestImplementation("androidx.test:runner:1.7.0")
    androidTestImplementation("androidx.test.espresso:espresso-core:3.7.0")
    androidTestImplementation("com.squareup.okhttp3:mockwebserver:4.12.0")
    debugImplementation("androidx.compose.ui:ui-test-manifest")
    testImplementation("com.squareup.okhttp3:mockwebserver:4.12.0")
    testImplementation("org.jetbrains.kotlinx:kotlinx-coroutines-test:1.10.2")
}
