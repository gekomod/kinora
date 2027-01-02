#!/usr/bin/env bash
# connectedDebugAndroidTest odinstalowuje aplikację, ale zrzuty w /sdcard/Download zostają.
status=0
classes="pl.kinora.${TEST_CLASS:-ScreensTest},pl.kinora.UpdateTest,pl.kinora.KinoraServerTest,pl.kinora.TranscodeTest"
[ -z "${ONLY:-}" ] || classes="pl.kinora.$ONLY"
run() {
  # Limit krótszy niż limit zadania, żeby zdążyć zebrać zrzuty i logi.
  timeout -k 20 "$1" gradle --no-daemon connectedDebugAndroidTest ${GRADLE_ARGS:-} \
    -Pandroid.testInstrumentationRunnerArguments.class="$classes"
}

# Emulator Androida 7 czasem staje, zanim test się zacznie. Wtedy przerywamy po 3,5 minuty i próbujemy drugi raz.
started() { timeout 10 adb shell ps 2>/dev/null | grep "pl\.kinora" >/dev/null; }
if [ "$(adb shell getprop ro.build.version.sdk | tr -d '\r')" -lt 26 ]; then
  gradle --no-daemon assembleDebug assembleDebugAndroidTest ${GRADLE_ARGS:-} || exit 1
  run 900 & job=$!
  ok=""
  for _ in $(seq 70); do
    sleep 3
    if started || ! kill -0 $job 2>/dev/null; then ok=1; break; fi
  done
  if [ -z "$ok" ]; then
    echo "::warning::Test nie ruszył, próbuję ponownie"
    timeout 20 adb shell "ps | grep -E 'pm|app_process|installd|dex2oat'; ls -l /data/local/tmp" || true
    pkill -P $job || true
    wait $job || true
    adb kill-server || true
    timeout 60 adb wait-for-device || true
    run 700 || status=$?
  else
    wait $job || status=$?
  fi
else
  run 1200 || status=$?
fi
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
