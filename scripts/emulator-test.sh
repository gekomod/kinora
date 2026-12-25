#!/usr/bin/env bash
# connectedDebugAndroidTest odinstalowuje aplikację, ale zrzuty w /sdcard/Download zostają.
status=0
gradle --no-daemon connectedDebugAndroidTest || status=$?
# Treść błędu testu do logu.
grep -rhA25 "<failure" app/build/outputs/androidTest-results | head -60 || true
mkdir -p screens
adb pull /sdcard/Download/kinora/. screens/ || true
adb logcat -d | grep -E "AndroidRuntime|System.err|pl\.kinora|FATAL|KinoraTrailer" | tail -60 || true
exit $status
