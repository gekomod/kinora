#!/usr/bin/env bash
# connectedDebugAndroidTest odinstalowuje aplikację, ale zrzuty w /sdcard/Download zostają.
status=0
gradle --no-daemon connectedDebugAndroidTest || status=$?
mkdir -p screens
adb pull /sdcard/Download/kinora/. screens/ || true
adb logcat -d -t 3000 > screens/logcat.txt || true
exit $status
