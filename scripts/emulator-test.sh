#!/usr/bin/env bash
# connectedDebugAndroidTest odinstalowuje aplikację, ale zrzuty w /sdcard/Download zostają.
status=0
gradle --no-daemon connectedDebugAndroidTest || status=$?
# Treść błędu testu do logu.
grep -rhA25 "<failure" app/build/outputs/androidTest-results | head -60 || true
mkdir -p screens
adb pull /sdcard/Download/kinora/. screens/ || true
adb logcat -d -t 3000 > screens/logcat.txt || true
exit $status
