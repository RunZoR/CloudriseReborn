#!/usr/bin/env bash
# Starts the container image the way a new owner would, as far as that is possible without the game.
# Use: try-image.sh <image>
set -euo pipefail
image=$1
volume=cloudrise-try-$$
trap 'docker volume rm -f "$volume" > /dev/null' EXIT
server() { docker run --rm -i --cap-drop ALL --security-opt no-new-privileges -v "$volume:/cloudrise/data" "$image" "$@"; }
step() { if "${@:2}"; then echo "ok  $1"; else echo "FAILED: $1"; exit 1; fi; }

step 'it does not run as root' test "$(docker run --rm --entrypoint id "$image" -u)" != 0
private=$(docker run --rm --entrypoint find "$image" /cloudrise -type f \( -path '*/data/*' -o -name '*.db' -o -name '*.pfx' -o -name 'oo2*' -o -name '*.log' -o -name 'server.json' \))
step "no game or player data inside $private" test -z "$private"
step 'it accepts the default settings' server --check-config
info=$(server --start-info)
step 'without a switch it stays inside the container' grep -q '"Mode":"local","Address":"127.0.0.1"' <<< "$info"
step 'an account can be created' server --create-admin tester <<< "$(head -c 24 /dev/urandom | base64)"
accounts=$(server --list-accounts)
step 'the account survives in the volume' grep -qP 'tester\tadmin' <<< "$accounts"
print=$(server --fingerprint)
step 'the certificate has a fingerprint' grep -qE '^[0-9A-F]{64}\s*$' <<< "$print"
code=0; answer=$(server --internet 2>&1) || code=$?
step 'without game data it says what is missing' test "$code" = 2 -a "${answer#*game data is missing}" != "$answer"
