#!/usr/bin/env bash
set -euo pipefail

# Build the solution and update the mod's metadata timestamp.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"

dotnet build "$project_dir/RotatingWinStreak.slnx" \
    /property:GenerateFullPaths=true \
    '/consoleloggerparameters:NoSummary;ForceNoAlign'
bash "$project_dir/scripts/linux/update-last-update-time.sh"
