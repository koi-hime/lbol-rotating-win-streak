#!/usr/bin/env bash
set -euo pipefail

# Build the detected project/solution and refresh this mod's metadata timestamp.
# Use --name NAME when the project root contains multiple mod projects.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"
source "$project_dir/scripts/linux/project-context.sh"
resolve_project_context "$project_dir" "$@"
if ((${#PROJECT_POSITIONAL_ARGS[@]})); then
    printf 'Usage: %s [--name PROJECT_NAME]\n' "$0" >&2
    exit 2
fi

dotnet build "$BUILD_TARGET" \
    /property:GenerateFullPaths=true \
    '/consoleloggerparameters:NoSummary;ForceNoAlign'
bash "$project_dir/scripts/linux/update-metadata-timestamp.sh"
