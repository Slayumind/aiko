#!/bin/bash
# Opens the accounts step of the first run in both languages, in a home folder of its own with a
# stand-in for Claude Code, and reads what the check says about its head. The app is the one in mac/build:
#   bash mac/Scripts/check-first-run.sh
set -uo pipefail
cd "$(dirname "$0")/.."

one() {
    home=$(mktemp -d /tmp/aiko-first-run.XXXXXX)
    data="$home/Library/Application Support/Aiko"
    mkdir -p "$data" "$home/.claude" "$home/.local/bin"
    printf '#!/bin/sh\necho "2.1.0 (Claude Code)"\n' > "$home/.local/bin/claude"
    chmod +x "$home/.local/bin/claude"
    printf '{"oauthAccount":{"emailAddress":"check@example.com"}}' > "$home/.claude.json"
    printf '{"schemaVersion":3,"checkUpdates":false,"sendStats":false,"terminalShown":true}' > "$data/settings.json"
    env -i PATH=/usr/bin:/bin HOME="$home" CFFIXED_USER_HOME="$home" SHELL=/bin/zsh TMPDIR="$TMPDIR" USER="$USER" \
        AIKO_TRY_LANGUAGE="$1" AIKO_TRY_FIRST_RUN=1 AIKO_TRY_SECONDS=2 \
        build/Aiko.app/Contents/MacOS/Aiko --try-wizard firstAccount > /dev/null 2>&1 &
    app=$!
    for _ in $(seq 40); do sleep 0.5; kill -0 $app 2>/dev/null || break; done
    kill -0 $app 2>/dev/null && { kill $app; echo "the app had to be stopped"; }
    said=$(grep -h "self test: first run .* the head" "$home/Library/Caches/Aiko/log.txt" | cut -c15-)
    echo "$1: ${said:-FAIL the check said nothing}"
    rm -rf "$home"
}

out=$(one Russian & one English & wait)
echo "$out" | sort
! echo "$out" | grep -q FAIL && [ "$(echo "$out" | grep -c " ok ")" = 2 ]
