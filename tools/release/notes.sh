#!/usr/bin/env bash
# Text of a release: what the changelog gained since the release before.
# Use: notes.sh <tag of the release before, or empty>
set -euo pipefail
before=${1:-}
if [ -n "$before" ] && git rev-parse -q --verify "refs/tags/$before" > /dev/null; then
  news=$(git diff --unified=0 "refs/tags/$before" HEAD -- CHANGELOG.md | sed -n 's/^+\(- \(New\|Improved\|Fixed\): .*\)$/\1/p')
else
  news=$(awk '/^## /{ if (seen++) exit } /^- (New|Improved|Fixed): /' CHANGELOG.md)
fi
cat <<TEXT
## What is new

${news:-Small changes without news for players.}

## Which file do I need?

| File | For |
|---|---|
| \`CloudriseReborn-windows-x64.zip\` | Windows 10 or 11. Unpack it and open \`launcher.cmd\` |
| \`CloudriseReborn-linux-x64.tar.gz\` | A server on Linux, see [HOSTING.md](https://github.com/RunZoR/CloudriseReborn/blob/main/docs/HOSTING.md#linux) |
| \`ghcr.io/runzor/cloudrisereborn\` | The same server as a Docker container, see [HOSTING.md](https://github.com/RunZoR/CloudriseReborn/blob/main/docs/HOSTING.md#docker) |

.NET is included. **The game is not:** you need your own installation of Swords of Legends Online, and the server reads its data from there on the first start.

Updating: stop the server and copy your old \`data\` folder into the new one. It holds your characters.
TEXT
