#!/usr/bin/env bash
set -euo pipefail

# Refresh mod metadata, then run the project with the .NET file watcher.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"

bash "$project_dir/scripts/linux/update-last-update-time.sh"
exec dotnet watch run --project "$project_dir/RotatingWinStreak.csproj"
