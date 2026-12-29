#!/bin/bash
# Checks that with motion off every action of the Mac window stands at its end at once, in a home folder
# of its own. The app is the one in mac/build. About 50 seconds:
#   bash mac/Scripts/check-calm.sh
set -uo pipefail
cd "$(dirname "$0")/.."

home=$(mktemp -d /tmp/aiko-calm.XXXXXX)
data="$home/Library/Application Support/Aiko"
mkdir -p "$data" "$home/.claude"
printf '{"schemaVersion":3,"ringEnvironment":"Main","environments":[{"name":"Main","configDirectories":["%s/.claude"],"directMode":false,"persona":true}]}' "$home" > "$data/environments.json"
printf '{"schemaVersion":3,"checkUpdates":false,"sendStats":false,"privacyAsked":true,"memoryShown":true,"meetAikoShown":true,"officeAskShown":true,"terminalShown":true}' > "$data/settings.json"

env -i PATH=/usr/bin:/bin HOME="$home" CFFIXED_USER_HOME="$home" SHELL=/bin/zsh TMPDIR="$TMPDIR" USER="$USER" \
  build/Aiko.app/Contents/MacOS/Aiko --try-calm > "$home/out.txt" 2>&1 &
app=$!
for _ in $(seq 240); do sleep 0.5; kill -0 $app 2>/dev/null || break; done
kill -0 $app 2>/dev/null && { kill $app; echo "the app had to be stopped"; }
lines=$(grep -h "self test: calm" "$home/Library/Caches/Aiko/log.txt")
passed=$(grep -c "calm ok without motion" <<< "$lines")
failed=$(grep -c "calm FAIL" <<< "$lines")
grep "calm FAIL" <<< "$lines"
grep -o "with motion the check sees.*\|skipped the actions with motion.*" <<< "$lines"
echo "calm: $passed actions stand at once, $failed do not"
rm -rf "$home"
# No line at all means that the app stopped before the end.
[ "$passed" -gt 20 ] && [ "$failed" -eq 0 ]
