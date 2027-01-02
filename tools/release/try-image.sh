#!/usr/bin/env bash
# Starts the container image the way a new owner would, as far as that is possible without the game.
# Use: try-image.sh <image> or try-image.sh --server <executable> for just the local pack rehearsal.
set -euo pipefail
step() { if "${@:2}"; then echo "ok  $1"; else echo "FAILED: $1"; exit 1; fi; }

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
pack=$work/game
mkdir "$pack"
if [[ $1 == --server ]]; then
    exe=$2
    mkdir "$work/players"
    server() { "$exe" --data "$work/players" "$@"; }
    with_pack() { server --pack "$pack/game.pack" --selftest schutz; }
    in_data() { (cd "$work/players" && sh -ec "$1"); }
else
    image=$1
    # Let Docker allocate a fresh volume even if a previous run was interrupted.
    volume=$(docker volume create)
    trap 'rm -rf "$work"; docker volume rm "$volume" > /dev/null' EXIT
    run=(docker run --rm -i --cap-drop ALL --security-opt no-new-privileges -v "$volume:/cloudrise/data")
    server() { "${run[@]}" "$image" "$@"; }
    with_pack() { "${run[@]}" -v "$pack:/cloudrise/game:ro" "$image" --internet --selftest schutz; }
    in_data() { "${run[@]}" --workdir /cloudrise/data --entrypoint sh "$image" -ec "$1"; }

    step 'it does not run as root' test "$(docker run --rm --entrypoint id "$image" -u)" != 0
    private=$(docker run --rm --entrypoint find "$image" /cloudrise -type f \( -path '*/data/*' -o -name '*.db' -o -name '*.pfx' -o -name 'oo2*' -o -name '*.pack' -o -name '*.log' -o -name 'server.json' \))
    step "no game or player data inside $private" test -z "$private"
    step 'it accepts the default settings' server --check-config
    info=$(server --start-info)
    step 'without a switch it stays inside the container' grep -q '"Mode":"local","Address":"127.0.0.1"' <<< "$info"
    print=$(server --fingerprint)
    step 'the certificate has a fingerprint' grep -qE '^[0-9A-F]{64}\s*$' <<< "$print"
fi

step 'an account can be created' server --create-admin tester <<< "$(head -c 24 /dev/urandom | base64)"
accounts=$(server --list-accounts)
step 'the account survives the next start' grep -q $'^tester\tadmin\t' <<< "$accounts"

# Match the old marker's index so only the export version calls for a new read.
in_data 'mkdir -p content; printf "146 1 1" > content/source-146.json'
before=$(in_data 'sha256sum players.db')
python3 - "$pack/game.pack" <<'PY'
import sys, zipfile
with zipfile.ZipFile(sys.argv[1], 'w') as z:
    z.writestr('about.txt', 'cloudrise-pack 1\n1 1\n')
    z.writestr('names.txt', '-\t\tdata/caches/all_tables.new_cache\n')
PY
chmod -R a+rX "$pack"
try_pack() {
    local code=0 answer markers after
    answer=$(with_pack 2>&1) || code=$?
    if [[ $code != 1 || $answer != *"$2"* || $answer != *"all_tables.new_cache is not in the game pack"* ]]; then
        printf 'FAILED: %s (exit %s)\n%s\n' "$1" "$code" "$answer" >&2
        exit 1
    fi
    echo "ok  $1 rejects the incomplete pack"
    markers=$(in_data 'find content -name "source*" -print')
    step "$1 leaves no export marker" test -z "$markers"
    after=$(in_data 'sha256sum players.db')
    step "$1 leaves the database unchanged" test "$after" = "$before"
}
try_pack upgrade 'because this server version needs it in a new form'
try_pack retry 'because it is not there yet or was not read completely'
remaining=$(server --list-accounts)
step 'the same administrator remains after both failures' test "$remaining" = "$accounts"

if [[ $1 != --server ]]; then
    code=0; answer=$(server --internet --selftest schutz 2>&1) || code=$?
    step 'without game data it says what is missing' test "$code" = 2 -a "${answer#*game data is missing}" != "$answer"
fi
