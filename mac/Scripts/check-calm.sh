#!/bin/bash
# Checks that the Mac window moves only when it should: with motion off every action stands at its end at
# once (--try-calm), and a window at rest takes almost no processor time (--try-idle). Each check has a
# home folder of its own, and the two run side by side. The app is the one in mac/build. About 75 seconds:
#   bash mac/Scripts/check-calm.sh
set -uo pipefail
cd "$(dirname "$0")/.."

# check <door> <the least lines with ok>
check() {
  local home data app lines passed failed
  home=$(mktemp -d "/tmp/aiko-$1.XXXXXX")
  data="$home/Library/Application Support/Aiko"
  mkdir -p "$data" "$home/.claude"
  printf '{"schemaVersion":3,"ringEnvironment":"Main","environments":[{"name":"Main","configDirectories":["%s/.claude"],"directMode":false,"persona":true}]}' "$home" > "$data/environments.json"
  printf '{"schemaVersion":3,"checkUpdates":false,"sendStats":false,"privacyAsked":true,"memoryShown":true,"meetAikoShown":true,"officeAskShown":true,"terminalShown":true}' > "$data/settings.json"

  env -i PATH=/usr/bin:/bin HOME="$home" CFFIXED_USER_HOME="$home" SHELL=/bin/zsh TMPDIR="$TMPDIR" USER="$USER" \
    build/Aiko.app/Contents/MacOS/Aiko "--try-$1" > "$home/out.txt" 2>&1 &
  app=$!
  for _ in $(seq 240); do sleep 0.5; kill -0 $app 2>/dev/null || break; done
  kill -0 $app 2>/dev/null && { kill $app; echo "$1: the app had to be stopped"; }
  lines=$(grep -h "self test: $1" "$home/Library/Caches/Aiko/log.txt")
  passed=$(grep -c "$1 ok" <<< "$lines")
  failed=$(grep -c "$1 FAIL" <<< "$lines")
  grep "$1 FAIL" <<< "$lines"
  grep -o "with motion the check sees.*\|skipped the actions with motion.*\|the check sees a window.*" <<< "$lines"
  echo "$1: $passed ok, $failed failed"
  rm -rf "$home"
  # Few lines mean that the app stopped before the end.
  [ "$passed" -ge "$2" ] && [ "$failed" -eq 0 ]
}

check calm 31 & calm=$!
check idle 10 & idle=$!
wait $calm; one=$?
wait $idle; two=$?
[ $one -eq 0 ] && [ $two -eq 0 ]
