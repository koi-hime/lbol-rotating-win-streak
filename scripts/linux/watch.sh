#!/usr/bin/env bash
set -euo pipefail

# Refresh metadata, then watch the detected project; --name NAME selects an alternate project.
project_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../.." && pwd)"
source "$project_dir/scripts/linux/project-context.sh"
resolve_project_context "$project_dir" "$@"
if ((${#PROJECT_POSITIONAL_ARGS[@]})); then
    printf 'Usage: %s [--name PROJECT_NAME]\n' "$0" >&2
    exit 2
fi

bash "$project_dir/scripts/linux/update-metadata-timestamp.sh"
exec dotnet watch run --project "$PROJECT_FILE"
