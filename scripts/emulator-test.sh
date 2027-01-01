#!/usr/bin/env bash
# connectedDebugAndroidTest odinstalowuje aplikację, ale zrzuty w /sdcard/Download zostają.
status=0
classes="pl.kinora.${TEST_CLASS:-ScreensTest},pl.kinora.UpdateTest,pl.kinora.KinoraServerTest,pl.kinora.TranscodeTest"
[ -z "${ONLY:-}" ] || classes="pl.kinora.$ONLY"
# Limit krótszy niż limit zadania, żeby zdążyć zebrać zrzuty i logi.
timeout -k 20 1200 gradle --no-daemon connectedDebugAndroidTest ${GRADLE_ARGS:-} \
  -Pandroid.testInstrumentationRunnerArguments.class="$classes" || status=$?
# Treść błędu testu do logu.
grep -rhA25 "<failure" app/build/outputs/androidTest-results app/build/android7/outputs/androidTest-results 2>/dev/null | head -60 || true
mkdir -p screens
adb pull /sdcard/Download/kinora/. screens/ || true
adb logcat -d | grep -E "AndroidRuntime|System.err|pl\.kinora|FATAL|KinoraTrailer" | tail -60 || true
adb logcat -d -s TVFOCUS || true
adb logcat -d -b crash | tail -60 || true
# Dlaczego system zakończył proces.
adb logcat -d -b events | grep -E "am_(kill|crash|proc_died|anr).*pl\.kinora" | tail -20 || true
exit $status
