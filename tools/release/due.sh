#!/usr/bin/env bash
# Is it time for the release of the day? Once after 21:00 in Berlin, and only if something changed since the last one.
# GitHub starts timed runs late or not at all. So whoever comes first after 21:00 publishes, also the next morning, and everybody after that finds it done.
# Use: due.sh <commit> <time the last release was published, or empty> <its commit, or empty>. Prints version= and due=
set -euo pipefail
export TZ=Europe/Berlin
commit=$1 published=${2:-} released=${3:-}
now=${NOW:-$(date +%s)}
day=$(date -d "@$now" +%F)
if [ "$now" -lt "$(date -d "$day 21:00" +%s)" ]; then day=$(date -d "$day 12:00 yesterday" +%F); fi
due=true
if [ -n "$published" ] && [ "$(date -d "$published" +%s)" -ge "$(date -d "$day 21:00" +%s)" ]; then due=false; fi
if [ "$commit" = "$released" ]; then due=false; fi
echo "version=${day//-/.}"
echo "due=$due"
