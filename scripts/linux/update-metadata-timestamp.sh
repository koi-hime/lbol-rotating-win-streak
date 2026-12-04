#!/usr/bin/env bash
set -euo pipefail

# Update the root modinfo.json timestamp before a build or release operation.
# This helper is independent of the selected project name.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"
modinfo="$project_dir/modinfo.json"
timestamp="$(date +%s)"

# Write through a temporary file so modinfo.json is replaced only after jq succeeds.
jq --argjson timestamp "$timestamp" '.LastUpdateTime = $timestamp' \
    "$modinfo" > "$modinfo.tmp"
mv "$modinfo.tmp" "$modinfo"

printf 'Updated LastUpdateTime in %s to %s\n' "$modinfo" "$timestamp"
