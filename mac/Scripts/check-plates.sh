#!/bin/bash
# Draws the Mac window in every state with a chosen item and measures its plates, in a home folder of
# its own. The app is the one in mac/build:
#   bash mac/Scripts/check-plates.sh        KEEP=1 leaves the pictures for a look
# AIKO_TRY_LANGUAGE=English|Russian draws them in that language.
set -uo pipefail
cd "$(dirname "$0")/.."

home=$(mktemp -d /tmp/aiko-look.XXXXXX)
data="$home/Library/Application Support/Aiko"
mkdir -p "$data" "$home/.claude" "$home/.claude-work" "$home/projects/app" "$home/pictures"
printf '{"oauthAccount":{"emailAddress":"check@example.com"}}' > "$home/.claude.json"
printf '{"oauthAccount":{"emailAddress":"work@example.com"}}' > "$home/.claude-work/.claude.json"
printf '{"schemaVersion":3,"ringEnvironment":"Main","environments":[{"name":"Main","configDirectories":["%s/.claude"],"directMode":false,"persona":true},{"name":"Work","configDirectories":["%s/.claude-work"],"directMode":false,"persona":false,"projectFolders":["%s/projects/app"]}]}' "$home" "$home" "$home" > "$data/environments.json"
printf '{"schemaVersion":3,"checkUpdates":false,"sendStats":false,"privacyAsked":true,"memoryShown":true,"meetAikoShown":true,"officeAskShown":true,"terminalShown":true}' > "$data/settings.json"

env -i PATH=/usr/bin:/bin HOME="$home" CFFIXED_USER_HOME="$home" SHELL=/bin/zsh TMPDIR="$TMPDIR" USER="$USER" \
  AIKO_TRY_LANGUAGE="${AIKO_TRY_LANGUAGE:-}" \
  build/Aiko.app/Contents/MacOS/Aiko --try-look "$home/pictures" > "$home/out.txt" 2>&1 &
app=$!
for _ in $(seq 120); do sleep 0.5; kill -0 $app 2>/dev/null || break; done
kill -0 $app 2>/dev/null && { kill $app; echo "the app had to be stopped"; }
grep -h "self test: look" "$home/Library/Caches/Aiko/log.txt" | grep FAIL
python3 ../tools/check-plates.py "$home"/pictures/*.ppm; code=$?
if [ "${KEEP:-}" = 1 ]; then echo "kept: $home"; else rm -rf "$home"; fi
exit $code
